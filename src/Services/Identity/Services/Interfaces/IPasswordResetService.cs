using Identity.Models.Responses;

namespace Identity.Services.Interfaces
{
    public interface IPasswordResetService
    {
        Task<PasswordResetResponse> ForgotPasswordAsync(string email);
        Task<PasswordResetResponse> ResetPasswordAsync(string email, string token, string newPassword);
        Task<PasswordResetResponse> ChangePasswordAsync(string userId, string currentPassword, string newPassword);
        Task<bool> CanRequestPasswordResetAsync(string email);
    }
}
