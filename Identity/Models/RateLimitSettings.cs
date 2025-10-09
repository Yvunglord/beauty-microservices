namespace Identity.Models
{
    public class RateLimitSettings
    {
        public int MaxLoginAttempts { get; set; } = 5;
        public int MaxLoginAttemptsPerIp { get; set; } = 10;
        public int MaxRegisterAttemptsPerIp { get; set; } = 3;
        public int BlockDurationMinutes { get; set; } = 15;
        public int GlobalRequestLimit { get; set; } = 100;
        public int GlobalRequestWindowMinutes { get; set; } = 1;
    }
}
