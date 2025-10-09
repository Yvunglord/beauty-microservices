using System.Diagnostics.Eventing.Reader;

namespace Identity.Services.Interfaces
{
    public interface IEmailService
    {
        Task<bool> SendEmailVerificationAsync(string email, string verificationToken, string userName);
        Task<bool> SendWelcomeEmailAsync(string email, string userName);
        Task<bool> SendPasswordResetEmailAsync(string email, string resetToken, string userName);
    }
}
