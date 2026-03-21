using Backend.Services;

namespace Backend.Tests.Fakes;

public class AlwaysRateLimitedVerifyService : IVerifyRateLimitService
{
    public Task<bool> IsRateLimitedAsync(int userId)  => Task.FromResult(true);
    public Task RecordFailedAttemptAsync(int userId)  => Task.CompletedTask;
    public Task ResetAsync(int userId)                => Task.CompletedTask;
}
