using Identity.Models.Responses;

namespace Identity.Services.Interfaces
{
    public interface IExternalAuthService
    {
        Task<AuthResponse?> AuthenticateGoogleAsync(string token, string ipAddress);
    }
}
