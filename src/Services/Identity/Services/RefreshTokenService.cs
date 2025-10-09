using Identity.Data;
using Identity.Models;
using Identity.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace Identity.Services
{
    public class RefreshTokenService : IRefreshTokenService
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _config;

        public RefreshTokenService(ApplicationDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        public async Task CleanupExpiredRefreshTokensAsync()
        {
            var expiredTokens = await _context.RefreshTokens
                .Where(rt => !rt.IsActive || rt.ExpiresAt < DateTime.UtcNow.AddDays(-7))
                .ToListAsync();

            _context.RefreshTokens.RemoveRange(expiredTokens);
            await _context.SaveChangesAsync();
        }

        public async Task<RefreshToken> GenerateRefreshTokenAsync(string userId, string ipAddress)
        {
            var randomBytes = new byte[64];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomBytes);

            var refreshToken = new RefreshToken
            {
                Token = Convert.ToBase64String(randomBytes),
                UserId = userId,
                IssuedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(Convert.ToDouble(_config["Jwt:RefreshTokenExpireDays"] ?? "1"))
            };

            _context.RefreshTokens.Add(refreshToken);
            await _context.SaveChangesAsync();

            return refreshToken;
        }

        public async Task<RefreshToken?> GetValidRefreshTokenAsync(string token, string userId)
        {
            var refreshToken = await _context.RefreshTokens
                .Include(rt => rt.User)
                .FirstOrDefaultAsync(rt => rt.Token == token && rt.UserId == userId);

            return refreshToken?.IsActive == true ? refreshToken : null;
        }

        public async Task RevokeAllRefreshTokensForUserAsync(string userId, string reason = "logout")
        {
            var activeTokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId && rt.IsActive)
                .ToListAsync();

            foreach (var token in activeTokens)
            {
                token.IsRevoked = true;
                token.RevokedReason = reason;
            }

            await _context.SaveChangesAsync();
        }

        public async Task RevokeRefreshTokenAsync(RefreshToken token, string? replacedByToken = null, string? reason = null)
        {
            token.IsRevoked = true;
            token.ReplacedByToken = replacedByToken;
            token.RevokedReason = reason ?? "revoked";

            _context.RefreshTokens.Update(token);
            await _context.SaveChangesAsync();
        }
    }
}
