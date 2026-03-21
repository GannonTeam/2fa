namespace Backend.Services;

public interface IRateLimitService
{
    Task<bool> IsRateLimitedAsync(int userId);
    Task RecordFailedAttemptAsync(int userId, string? ipAddress);
}
