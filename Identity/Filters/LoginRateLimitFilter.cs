using Identity.Services;
using Identity.Models.Requests;
using Identity.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Identity.Filters
{
    public class LoginRateLimitFilter : IAsyncActionFilter
    {
        private readonly IRateLimitService _rateLimitService;
        private readonly ILogger<LoginRateLimitFilter> _logger;

        public LoginRateLimitFilter(IRateLimitService rateLimitService, ILogger<LoginRateLimitFilter> logger)
        {
            _rateLimitService = rateLimitService;
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var loginRequest = context.ActionArguments["request"] as AuthRequest;
            if (loginRequest == null)
            {
                await next();
                return;
            }

            var ipAddress = GetClientIpAddress(context.HttpContext);

            if (await _rateLimitService.IsIpBlockedAsync(ipAddress))
            {
                context.Result = new ObjectResult(new
                {
                    Message = "Too many login attempts from your IP address. Please try again later.",
                    RetryAfter = "15 minutes"
                })
                {
                    StatusCode = 429
                };
                return;
            }

            if (await _rateLimitService.IsLoginBlockedAsync(loginRequest.Email))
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