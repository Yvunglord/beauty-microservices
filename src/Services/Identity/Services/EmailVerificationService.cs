using Identity.Models;
using Identity.Models.Responses;
using Identity.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;

namespace Identity.Services
{
    public class EmailVerificationService : IEmailVerificationService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailService _emailService;
        private readonly ILogger<EmailVerificationService> _logger;

        public EmailVerificationService(UserManager<ApplicationUser> userManager,
            IEmailService emailService, ILogger<EmailVerificationService> logger)
        {
            _userManager = userManager;
            _emailService = emailService;
            _logger = logger;
        }

        public async Task<EmailVerificationResponse> GenerateVerificationTokenAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return new EmailVerificationResponse
                {
                    Success = false,
                    Message = "User not found"
                };
            }

            if (user.EmailConfirmed)
            {
                return new EmailVerificationResponse
                {
                    Success = true,
                    Message = "User already verified",
                    EmailConfirmed = true
                };
            }

            var token = GenerateSecureToken();
            user.EmailVerificationToken = token;
            user.EmailVerificationTokenExpires = DateTime.UtcNow.AddHours(24);

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                _logger.LogError("Failed to update user with verification token: {Errors}",
                   string.Join(", ", result.Errors.Select(e => e.Description)));
                return new EmailVerificationResponse
                {
                    Success = false,
                    Message = "Failed to generate verification token"
                };
            }

            var emailSent = await _emailService.SendEmailVerificationAsync(user.Email!, token, user.UserName ?? user.Email!);
            if (!emailSent)
            {
                return new EmailVerificationResponse
                {
                    Success = false,
                    Message = "Failed to send verification email"
                };
            }

            _logger.LogInformation("Verification email sent to {Email}", email);
            return new EmailVerificationResponse
            {
                Success = true,
                Message = "Verification email sent successfully"
            };
        }

        public async Task<bool> IsEmailVerifiedAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            return user?.EmailConfirmed == true;
        }

        public async Task<EmailVerificationResponse> ResendVerificationEmailAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return new EmailVerificationResponse
                {
                    Success = false,
                    Message = "User not found"
                };
            }

            if (user.EmailConfirmed)
            {
                return new EmailVerificationResponse
                {
                    Success = true,
                    Message = "User already verified",
                    EmailConfirmed = true
                };
            }

            user.EmailVerificationToken = null;
            user.EmailVerificationTokenExpires = null;
            await _userManager.UpdateAsync(user);

            return await GenerateVerificationTokenAsync(email);
        }

        public async Task<EmailVerificationResponse> VerifyEmailAsync(string email, string token)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return new EmailVerificationResponse
                {
                    Success = false,
                    Message = "User not found"
                };
            }

            if (user.EmailConfirmed)
            {
                return new EmailVerificationResponse
                {
                    Success = true,
                    Message = "User already verified",
                    EmailConfirmed = true
                };
            }

            if (string.IsNullOrEmpty(user.EmailVerificationToken) ||
                user.EmailVerificationToken != token ||
                user.EmailVerificationTokenExpires < DateTime.UtcNow)
            {
                return new EmailVerificationResponse
                {
                    Success = false,
                    Message = "Invalid or expired verification token"
                };
            }

            user.EmailConfirmed = true;
            user.EmailVerificationToken = null;
            user.EmailVerificationTokenExpires = null;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                _logger.LogError("Failed to verify email for user {Email}: {Errors}",
                    email, string.Join(", ", result.Errors.Select(e => e.Description)));
                return new EmailVerificationResponse
                {
                    Success = false,
                    Message = "Failed to verify email"
                };
            }

            if (!user.WelcomeEmailSent)
            {
                await _emailService.SendWelcomeEmailAsync(user.Email!, user.UserName ?? user.Email!);
                user.WelcomeEmailSent = true;
                await _userManager.UpdateAsync(user);
            }

            _logger.LogInformation("Email verified successfully for {Email}", email);
            return new EmailVerificationResponse
            {
                Success = true,
                Message = "Email verified successfully",
                EmailConfirmed = true
            };
        }

        private string GenerateSecureToken()
        { 
            var randomBytes = new byte[32];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomBytes);

            return Convert.ToBase64String(randomBytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .Replace("=", "");
        }
    }
}
