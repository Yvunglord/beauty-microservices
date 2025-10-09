using AspNetCoreRateLimit;
using Microsoft.Extensions.Configuration;

namespace Identity.Configuration
{
    public static class RateLimitConfig
    {
        public static void ConfigureRateLimiting(IServiceCollection services, IConfiguration config)
        {
            services.AddMemoryCache();

            services.Configure<IpRateLimitOptions>(config.GetSection("IpRateLimiting"));
            services.Configure<IpRateLimitPolicies>(config.GetSection("IpRateLimitingPolicies"));
            services.Configure<ClientRateLimitOptions>(config.GetSection("ClientRateLimiting"));
            services.Configure<ClientRateLimitPolicies>(config.GetSection("ClientRateLimitingPolicies"));

            services.AddInMemoryRateLimiting();
            services.AddSingleton<IRateLimitConfiguration, RateLimitConfiguration>();
        }
    }
}
