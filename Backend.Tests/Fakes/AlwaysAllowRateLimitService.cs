using Backend.Services;

namespace Backend.Tests.Fakes;

/// <summary>
/// IRateLimitService stub that always allows requests (never rate-limits).
/// Used as the default in CustomWebApplicationFactory.
/// </summary>
public class AlwaysAllowRateLimitService : IRateLimitService
{
    public Task<bool> IsRateLimitedAsync(int userId)
        => Task.FromResult(false);

    public Task RecordFailedAttemptAsync(int userId, string? ipAddress)
        => Task.CompletedTask;
}
