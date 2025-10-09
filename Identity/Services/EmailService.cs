using Identity.Services.Interfaces;
using System.Net.Mail;

namespace Identity.Services
{
    public class EmailService : IEmailService
    {
        private readonly ILogger<EmailService> _logger;
        private readonly IConfiguration _config;

        public EmailService(ILogger<EmailService> logger, IConfiguration config)
        {
            _logger = logger;
            _config = config;
        }

        public async Task<bool> SendEmailVerificationAsync(string email, string verificationToken, string userName)
        {
            try
            {
                var emailClient = new SmtpClient(_config["Email:SmtpHost"]);
                var message = new MailMessage
                {
                    From = new MailAddress(_config["Email:FromAddress"] ?? string.Empty),
                    Subject = "Verify your email address",
                    Body = $"Hello {userName}, please verify your email using this token: {verificationToken}",
                    IsBodyHtml = true
                };

                message.To.Add(email);
                await emailClient.SendMailAsync(message);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send verification email to {Email}", email);
                return false;
            }
        }

        public Task<bool> SendPasswordResetEmailAsync(string email, string resetToken, string userName)
        {
            throw new NotImplementedException();
        }

        public Task<bool> SendWelcomeEmailAsync(string email, string userName)
        {
            throw new NotImplementedException();
        }
    }
}
