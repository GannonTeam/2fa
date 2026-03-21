using Backend.Services;

namespace Backend.Tests.Fakes;

public class CountingVerifyRateLimitService : IVerifyRateLimitService
{
    public int RecordFailedAttemptCallCount { get; private set; }
    public int ResetCallCount               { get; private set; }
    private readonly bool _isLimited;

    public CountingVerifyRateLimitService(bool isLimited = false)
        => _isLimited = isLimited;

    public Task<bool> IsRateLimitedAsync(int userId)
        => Task.FromResult(_isLimited);

    public Task RecordFailedAttemptAsync(int userId)
    {
        RecordFailedAttemptCallCount++;
        return Task.CompletedTask;
    }

    public Task ResetAsync(int userId)
    {
        ResetCallCount++;
        return Task.CompletedTask;
    }
}
