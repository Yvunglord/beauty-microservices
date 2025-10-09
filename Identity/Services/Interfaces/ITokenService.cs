using Identity.Models;
using Identity.Models.Responses;

namespace Identity.Services.Interfaces
{
    public interface ITokenService
    {
        string GenerateJwtToken(ApplicationUser user);
        Task<AuthResponse> GenerateAuthResponseAsync(ApplicationUser user, string ipAddress);
    }
}
