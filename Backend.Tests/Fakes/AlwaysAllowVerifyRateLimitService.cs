using Backend.Services;

namespace Backend.Tests.Fakes;

public class AlwaysAllowVerifyRateLimitService : IVerifyRateLimitService
{
    public Task<bool> IsRateLimitedAsync(int userId)  => Task.FromResult(false);
    public Task RecordFailedAttemptAsync(int userId)  => Task.CompletedTask;
    public Task ResetAsync(int userId)                => Task.CompletedTask;
}
