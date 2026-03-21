using Backend.Settings;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Backend.Services;

public class RedisRateLimitService : IRateLimitService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly RateLimitSettings _settings;

    public RedisRateLimitService(IConnectionMultiplexer redis, IOptions<RateLimitSettings> opts)
    {
        _redis = redis;
        _settings = opts.Value;
    }

    public async Task<bool> IsRateLimitedAsync(int userId)
    {
        var db = _redis.GetDatabase();
        var key = $"ratelimit:user:{userId}";
        var value = await db.StringGetAsync(key);
        if (value.IsNull)
            return false;
        if (int.TryParse(value, out int count))
            return count >= _settings.MaxFailedAttempts;
        return false;
    }

    public async Task RecordFailedAttemptAsync(int userId, string? ipAddress)
    {
        var db = _redis.GetDatabase();
        var key = $"ratelimit:user:{userId}";
        await db.StringIncrementAsync(key);
        await db.KeyExpireAsync(key, TimeSpan.FromMinutes(_settings.WindowMinutes));
    }
}
