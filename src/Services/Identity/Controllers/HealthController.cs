using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Identity.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class HealthController : ControllerBase
    {
        private readonly HealthCheckService _healthCheckService;
        private readonly ILogger<HealthController> _logger;

        public HealthController(
            HealthCheckService healthCheckService,
            ILogger<HealthController> logger)
        {
            _healthCheckService = healthCheckService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> GetHealth()
        {
            try
            {
                var report = await _healthCheckService.CheckHealthAsync();
                var status = report.Status == HealthStatus.Healthy ? 200 : 503;

                var response = new
                {
                    Status = report.Status.ToString(),
                    Timestamp = DateTime.UtcNow,
                    Checks = report.Entries.Select(e => new
                    {
                        Name = e.Key,
                        Status = e.Value.Status.ToString(),
                        Duration = e.Value.Duration,
                        Description = e.Value.Description,
                        Exception = e.Value.Exception?.Message
                    })
                };

                return status == 200 ? Ok(response) : StatusCode(status, response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Health check failed");
                return StatusCode(503, new { Status = "Unhealthy", Error = ex.Message });
            }
        }

        [HttpGet("ready")]
        public async Task<IActionResult> GetReadiness()
        {
            var report = await _healthCheckService.CheckHealthAsync(check => check.Tags.Contains("ready"));
            return report.Status == HealthStatus.Healthy ? Ok("Ready") : StatusCode(503, "Not Ready");
        }

        [HttpGet("live")]
        public async Task<IActionResult> GetLiveness()
        {
            var report = await _healthCheckService.CheckHealthAsync(check => check.Tags.Contains("live"));
            return report.Status == HealthStatus.Healthy ? Ok("Alive") : StatusCode(503, "Unhealthy");
        }
    }
}