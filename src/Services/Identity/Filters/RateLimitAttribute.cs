using Identity.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Identity.Filters
{
    [AttributeUsage(AttributeTargets.Method)]
    public class RateLimitAttribute : ActionFilterAttribute
    {
        public string Scope { get; set; } = "global";
        public int MaxRequests { get; set; } = 5;
        public int TimeWindowMinutes { get; set; } = 1;

        public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var rateLimitService = context.HttpContext.RequestServices.GetService<IRateLimitService>();
            var logger = context.HttpContext.RequestServices.GetService<ILogger<RateLimitAttribute>>();

            if (rateLimitService == null)
            {
                await next();
                return;
            }

            var email = context.HttpContext.User.Identity?.Name;
            var ipAddress = GetClientIpAddress(context.HttpContext);

            if (await rateLimitService.IsIpBlockedAsync(ipAddress))
            {
                context.Result = new ObjectResult(new
                {
                    Message = "Too many requests from your IP address. Please try again later.",
                    RetryAfter = "15 minutes"
                })
                {
                    StatusCode = 429
                };
                return;
            }

            if (!string.IsNullOrEmpty(email) && await rateLimitService.IsLoginBlockedAsync(email))
            {
                context.Result = new ObjectResult(new
                {
                    Message = "Account temporarily locked due to too many failed attempts.",
                    RetryAfter = "15 minutes"
                })
                {
                    StatusCode = 429
                };
                return;
            }

            await next();
        }

        private string GetClientIpAddress(HttpContext context)
        {
            return context.Request.Headers["X-Forwarded-For"].FirstOrDefault() ??
                   context.Connection.RemoteIpAddress?.ToString() ??
                   "unknown";
        }
    }
}
