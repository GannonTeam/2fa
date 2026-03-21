namespace Backend.Services;

public interface IVerifyRateLimitService
{
    Task<bool> IsRateLimitedAsync(int userId);
    Task RecordFailedAttemptAsync(int userId);
    Task ResetAsync(int userId);
}
