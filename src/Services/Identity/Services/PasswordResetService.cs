using Identity.Models;
using Identity.Models.Responses;
using Identity.Services.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Identity.Services
{
    public class PasswordResetService : IPasswordResetService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailService _emailService;
        private readonly ILogger<PasswordResetService> _logger;
        private readonly IRefreshTokenService _refreshTokenService;

        public PasswordResetService(UserManager<ApplicationUser> userManager,
            IEmailService emailService, ILogger<PasswordResetService> logger,
            IRefreshTokenService refreshTokenService)
        {
            _userManager = userManager;
            _emailService = emailService;
            _logger = logger;
            _refreshTokenService = refreshTokenService;
        }

        public async Task<bool> CanRequestPasswordResetAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null) return true;

            if (user.PasswordResetAttempts >= 5 &&
                user.LastPasswordResetRequest.HasValue &&
                user.LastPasswordResetRequest.Value.AddHours(1) > DateTime.UtcNow)
            { 
                return false;
            }

            if (user.LastPasswordResetRequest.HasValue &&
                user.LastPasswordResetRequest.Value.AddHours(1) <= DateTime.UtcNow)
            {
                user.PasswordResetAttempts = 0;
                await _userManager.UpdateAsync(user);
            }

            return true;
        }

        public async Task<PasswordResetResponse> ChangePasswordAsync(string userId, string currentPassword, string newPassword)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return new PasswordResetResponse
                {
                    Success = false,
                    Message = "If the email exists, a password reset link has been sent"
                };
            }

            var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);

            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                _logger.LogWarning("Password change failed for user {UserId}: {Errors}", userId, errors);

                return new PasswordResetResponse
                {
                    Success = false,
                    Message = errors
                };
            }

            await _refreshTokenService.RevokeAllRefreshTokensForUserAsync(userId, "password changed");

            _logger.LogInformation("Password changed successfully for user {UserId}", userId);
            return new PasswordResetResponse
            {
                Success = true,
                Message = "Password changed successfully"
            };
        }

        public async Task<PasswordResetResponse> ForgotPasswordAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return new PasswordResetResponse
                {
                    Success = true,
                    Message = "If the email exists, a password reset link has been sent"
                };
            }

            if (!await CanRequestPasswordResetAsync(email))
            {
                return new PasswordResetResponse
                {
                    Success = false,
                    Message = "Too many password reset attempts. Please try again later."
                };
            }

            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encodedToken = Uri.EscapeDataString(resetToken);

            user.LastPasswordResetRequest = DateTime.UtcNow;
            user.PasswordResetAttempts++;
            await _userManager.UpdateAsync(user);

            var emailSent = await _emailService.SendPasswordResetEmailAsync(user.Email!, encodedToken, user.UserName ?? user.Email!);

            if (!emailSent)
            {
                return new PasswordResetResponse
                {
                    Success = false,
                    Message = "Failed to send password reset email"
                };
            }

            _logger.LogInformation("Password reset email sent to {Email}", email);
            return new PasswordResetResponse
            {
                Success = true,
                Message = "If the email exists, a password reset link has been sent"
            };
        }

        public async Task<PasswordResetResponse> ResetPasswordAsync(string email, string token, string newPassword)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return new PasswordResetResponse
                {
                    Success = false,
                    Message = "If the email exists, a password reset link has been sent"
                };
            }

            try
            {
                var decodedToken = Uri.UnescapeDataString(token);
                var result = await _userManager.ResetPasswordAsync(user, decodedToken, newPassword);

                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    _logger.LogWarning("Password reset failed for {Email}: {Errors}", email, errors);

                    return new PasswordResetResponse
                    {
                        Success = false,
                        Message = "Invalid or expired reset token"
                    };
                }

                user.PasswordResetAttempts = 0;
                await _userManager.UpdateAsync(user);

                await _refreshTokenService.RevokeAllRefreshTokensForUserAsync(user.Id, "password changed");

                _logger.LogInformation("Password reset successful for {Email}", email);
                return new PasswordResetResponse
                {
                    Success = true,
                    Message = "Password has been reset successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resetting password for {Email}", email);
                return new PasswordResetResponse
                {
                    Success = false,
                    Message = "An error occurred while resetting password"
                };
            }
        }
    }
}
