namespace Identity.Services.Interfaces
{
    public interface IRateLimitService
    {
        Task<bool> IsLoginBlockedAsync(string email);
        Task<bool> IsIpBlockedAsync(string ipAddress);
        Task RecordFailedLoginAttemptAsync(string email, string ipAddress);
        Task RecordSuccessfulLoginAsync(string email);
        Task<int> GetRemainingAttemptsAsync(string email);
    }
}
