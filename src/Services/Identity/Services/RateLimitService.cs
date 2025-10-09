using Identity.Models;
using Identity.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Identity.Services
{
    public class RateLimitService : IRateLimitService
    {
        private readonly IMemoryCache _cache;
        private readonly ILogger<RateLimitService> _logger;
        private readonly RateLimitSettings _settings;

        public RateLimitService(
            IMemoryCache cache,
            ILogger<RateLimitService> logger,
            IOptions<RateLimitSettings> settings)
        {
            _cache = cache;
            _logger = logger;
            _settings = settings.Value;
        }

        public async Task<bool> IsLoginBlockedAsync(string email)
        {
            var key = $"login_attempts_{email.ToLowerInvariant()}";
            if (_cache.TryGetValue<LoginAttempts>(key, out var attempts))
            {
                if (attempts!.IsBlocked && attempts.BlockedUntil > DateTime.UtcNow)
                {
                    _logger.LogWarning("Login blocked for {Email} until {BlockedUntil}",
                        email, attempts.BlockedUntil);
                    return true;
                }
            }
            return false;
        }

        public async Task<bool> IsIpBlockedAsync(string ipAddress)
        {
            var key = $"ip_attempts_{ipAddress}";
            if (_cache.TryGetValue<LoginAttempts>(key, out var attempts))
            {
                if (attempts!.IsBlocked && attempts.BlockedUntil > DateTime.UtcNow)
                {
                    _logger.LogWarning("IP blocked: {IpAddress} until {BlockedUntil}",
                        ipAddress, attempts.BlockedUntil);
                    return true;
                }
            }
            return false;
        }

        public async Task RecordFailedLoginAttemptAsync(string email, string ipAddress)
        {
            var emailKey = $"login_attempts_{email.ToLowerInvariant()}";
            var ipKey = $"ip_attempts_{ipAddress}";

            // Обработка попыток по email
            var emailAttempts = await GetOrCreateAttemptsAsync(emailKey);
            emailAttempts.FailedAttempts++;
            emailAttempts.LastAttempt = DateTime.UtcNow;

            if (emailAttempts.FailedAttempts >= _settings.MaxLoginAttempts)
            {
                emailAttempts.IsBlocked = true;
                emailAttempts.BlockedUntil = DateTime.UtcNow.AddMinutes(_settings.BlockDurationMinutes);
                _logger.LogWarning("Account {Email} blocked due to {Attempts} failed attempts",
                    email, emailAttempts.FailedAttempts);
            }

            _cache.Set(emailKey, emailAttempts, TimeSpan.FromHours(24));

            // Обработка попыток по IP
            var ipAttempts = await GetOrCreateAttemptsAsync(ipKey);
            ipAttempts.FailedAttempts++;
            ipAttempts.LastAttempt = DateTime.UtcNow;

            if (ipAttempts.FailedAttempts >= _settings.MaxLoginAttemptsPerIp)
            {
                ipAttempts.IsBlocked = true;
                ipAttempts.BlockedUntil = DateTime.UtcNow.AddMinutes(_settings.BlockDurationMinutes);
                _logger.LogWarning("IP {IpAddress} blocked due to {Attempts} failed attempts",
                    ipAddress, ipAttempts.FailedAttempts);
            }

            _cache.Set(ipKey, ipAttempts, TimeSpan.FromHours(24));
        }

        public async Task RecordSuccessfulLoginAsync(string email)
        {
            var emailKey = $"login_attempts_{email.ToLowerInvariant()}";
            var emailAttempts = await GetOrCreateAttemptsAsync(emailKey);
            emailAttempts.FailedAttempts = 0; // Сбрасываем счетчик при успешном входе
            emailAttempts.IsBlocked = false;
            _cache.Set(emailKey, emailAttempts, TimeSpan.FromHours(24));
        }

        public async Task<int> GetRemainingAttemptsAsync(string email)
        {
            var key = $"login_attempts_{email.ToLowerInvariant()}";
            if (_cache.TryGetValue<LoginAttempts>(key, out var attempts))
            {
                return Math.Max(0, _settings.MaxLoginAttempts - attempts!.FailedAttempts);
            }
            return _settings.MaxLoginAttempts;
        }

        private async Task<LoginAttempts> GetOrCreateAttemptsAsync(string key)
        {
            if (_cache.TryGetValue<LoginAttempts>(key, out var attempts))
            {
                return attempts!;
            }
            return new LoginAttempts();
        }

        private class LoginAttempts
        {
            public int FailedAttempts { get; set; }
            public DateTime LastAttempt { get; set; } = DateTime.UtcNow;
            public bool IsBlocked { get; set; }
            public DateTime? BlockedUntil { get; set; }
        }
    }
}
