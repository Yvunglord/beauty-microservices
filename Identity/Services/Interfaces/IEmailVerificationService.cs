using Identity.Models.Responses;

namespace Identity.Services.Interfaces
{
    public interface IEmailVerificationService
    {
        Task<EmailVerificationResponse> GenerateVerificationTokenAsync(string email);
        Task<EmailVerificationResponse> VerifyEmailAsync(string email, string token);
        Task<bool> IsEmailVerifiedAsync(string email);
        Task<EmailVerificationResponse> ResendVerificationEmailAsync(string email);
    }
}
