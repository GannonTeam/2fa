using Backend.Services;

namespace Backend.Tests.Fakes;

/// <summary>
/// IRateLimitService stub that always reports the user as rate-limited.
/// Used by the Login_RateLimited_Returns429 test via a secondary factory.
/// </summary>
public class AlwaysRateLimitedService : IRateLimitService
{
    public Task<bool> IsRateLimitedAsync(int userId)
        => Task.FromResult(true);

    public Task RecordFailedAttemptAsync(int userId, string? ipAddress)
        => Task.CompletedTask;
}
