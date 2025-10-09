using Identity.Models;
using System.Runtime.CompilerServices;

namespace Identity.Services.Interfaces
{
    public interface IRefreshTokenService
    {
        Task<RefreshToken> GenerateRefreshTokenAsync(string userId, string ipAddress);
        Task<RefreshToken?> GetValidRefreshTokenAsync(string token, string userId);
        Task RevokeRefreshTokenAsync(RefreshToken token, string? replacedByToken = null, string? reason = null);
        Task RevokeAllRefreshTokensForUserAsync(string userId, string reason = "logout");
        Task CleanupExpiredRefreshTokensAsync();
    }
}
