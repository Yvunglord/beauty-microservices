using Microsoft.AspNetCore.Identity;
using System.Runtime.InteropServices.Marshalling;

namespace Identity.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string? GoogleId { get; set; }
        public string? PictureUrl { get; set; }
        public DateTime? EmailVerificationTokenExpires { get; set; }
        public string? EmailVerificationToken { get; set; }
        public bool WelcomeEmailSent { get; set; }
        public DateTime? LastPasswordResetRequest { get; set; }
        public int PasswordResetAttempts { get; set; }

        public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    }
}
