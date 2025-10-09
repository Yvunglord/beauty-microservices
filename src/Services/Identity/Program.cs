using Duende.IdentityServer;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Identity.Configuration;
using Identity.Data;
using Identity.Middleware;
using Identity.Models.Entities;
using Identity.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;
using StackExchange.Redis;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

// Настройка Serilog
builder.Host.UseSerilog();

// Database
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.MigrationsAssembly("Identity")));

// Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireDigit = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredUniqueChars = 4;

    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;

    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// IdentityServer
builder.Services.AddIdentityServer(options =>
{
    options.Events.RaiseErrorEvents = true;
    options.Events.RaiseInformationEvents = true;
    options.Events.RaiseFailureEvents = true;
    options.Events.RaiseSuccessEvents = true;

    options.EmitStaticAudienceClaim = true;
    options.IssuerUri = builder.Configuration["IdentityServer:IssuerUri"];
})
.AddDeveloperSigningCredential() // ЗАМЕНИТЬ В PRODUCTION!
.AddConfigurationStore(options =>
{
    options.ConfigureDbContext = b =>
        b.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"),
            sql => sql.MigrationsAssembly("Identity"));
})
.AddOperationalStore(options =>
{
    options.ConfigureDbContext = b =>
        b.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"),
            sql => sql.MigrationsAssembly("Identity"));

    options.EnableTokenCleanup = true;
    options.TokenCleanupInterval = 3600;
})
.AddAspNetIdentity<ApplicationUser>()
.AddProfileService<ProfileService>();

// Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Identity Service API",
        Version = "v1",
        Description = "Microservice for user authentication and authorization"
    });

    // Добавляем поддержку JWT в Swagger
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Authentication & Authorization
builder.Services.AddAuthentication()
.AddLocalApi("Bearer", options =>
{
    options.ExpectedScope = "api";
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Bearer", policy =>
    {
        policy.AddAuthenticationSchemes("Bearer");
        policy.RequireAuthenticatedUser();
    });
});

// Rate Limiting
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("LoginPolicy", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString(),
            _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(15)
            }));
});

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowedOrigins", policy =>
    {
        var origins = configuration["Cors:AllowedOrigins"]?.Split(',')
                     ?? throw new Exception("CORS origins not configured");

        policy.WithOrigins(origins)
              .WithHeaders("Authorization", "Content-Type", "X-Requested-With")
              .WithMethods("GET", "POST", "PUT", "DELETE")
              .AllowCredentials();
    });
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// Health Checks
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ApplicationDbContext>("database", tags: new[] { "ready", "live" })
    /*.AddRedis(builder.Configuration.GetConnectionString("Redis"), "redis", tags: new[] { "ready", "live" })*/
    .AddOpenIdConnectServer(new Uri(builder.Configuration["IdentityServer:IssuerUri"] + "/.well-known/openid-configuration"),
        "identityserver", tags: new[] { "ready", "live" });

// Exception Handling
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Services
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ProfileService>();

// Redis
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
    ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")));

builder.Services.AddControllers();
builder.Services.AddRazorPages();

var app = builder.Build();

// Middleware pipeline
app.UseSerilogRequestLogging();
app.UseExceptionHandler();

app.UseCors("AllowedOrigins");

// Apply migrations and seed data
using (var scope = app.Services.CreateScope())
{
    try
    {
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var configContext = scope.ServiceProvider.GetRequiredService<ConfigurationDbContext>();
        var persistedGrantContext = scope.ServiceProvider.GetRequiredService<PersistedGrantDbContext>();

        Log.Information("Applying database migrations...");

        var canConnect = await context.Database.CanConnectAsync();
        Log.Information("Database connection: {CanConnect}", canConnect);

        if (!canConnect)
        {
            Log.Error("Cannot connect to database. Please check connection string and PostgreSQL server.");
            throw new InvalidOperationException("Cannot connect to database");
        }

        await context.Database.MigrateAsync();
        Log.Information("Main database migrations applied");

        await configContext.Database.MigrateAsync();
        await persistedGrantContext.Database.MigrateAsync();
        Log.Information("IdentityServer database migrations applied");

        //await SeedData.EnsureSeedData(scope.ServiceProvider);
        Log.Information("Database seeding completed successfully");
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Application startup failed: migrations or seeding error");

        if (app.Environment.IsProduction())
        {
            Log.Warning("Continuing without seed data in production");
        }
        else
        {
            throw;
        }
    }
}

// Swagger только для Development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Identity Service API v1");
        options.RoutePrefix = "swagger"; // Теперь Swagger будет доступен по /swagger
        options.DocumentTitle = "Identity Service API Documentation";
    });
}

/*if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
    app.UseHsts();
}*/

app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();
app.UseIdentityServer();
app.UseAuthorization();

// Health check endpoints
app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
app.MapHealthChecks("/health/live", new() { Predicate = check => check.Tags.Contains("live") });

app.MapControllers();
app.MapRazorPages();

/*app.MapGet("/", async (HttpContext context) =>
{
    if (context.RequestServices.GetService<IWebHostEnvironment>()?.IsDevelopment() == true)
    {
        context.Response.Redirect("/swagger");
    }
    else
    {
        context.Response.Redirect("/health");
    }

    await Task.CompletedTask;
});*/

app.MapGet("/", async (HttpContext context) =>
{
    context.Response.Redirect("/test-ui.html");
    await Task.CompletedTask;
});

try
{
    Log.Information("Starting Identity Service");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}