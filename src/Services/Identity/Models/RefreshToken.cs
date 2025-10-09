namespace Identity.Models
{
    public class RefreshToken
    {
        public int Id { get; set; }
        public string Token { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
        public DateTime ExpiresAt { get; set; }
        public bool IsUsed { get; set; }
        public bool IsRevoked { get; set; }
        public string? ReplacedByToken { get; set; }
        public string? RevokedReason { get; set; }

        public virtual ApplicationUser User { get; set; } = null!;
        public bool IsActive => !IsUsed && !IsRevoked && DateTime.UtcNow <= ExpiresAt;
    }
}
