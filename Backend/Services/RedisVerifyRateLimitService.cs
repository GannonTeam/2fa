using Backend.Settings;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Backend.Services;

public class RedisVerifyRateLimitService : IVerifyRateLimitService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly VerifyRateLimitSettings _settings;

    public RedisVerifyRateLimitService(IConnectionMultiplexer redis, IOptions<VerifyRateLimitSettings> opts)
    {
        _redis = redis;
        _settings = opts.Value;
    }

    public async Task<bool> IsRateLimitedAsync(int userId)
    {
        var db = _redis.GetDatabase();
        var key = $"verifylimit:user:{userId}";
        var value = await db.StringGetAsync(key);
        if (value.IsNull)
            return false;
        if (int.TryParse(value, out int count))
            return count >= _settings.MaxFailedAttempts;
        return false;
    }

    public async Task RecordFailedAttemptAsync(int userId)
    {
        var db = _redis.GetDatabase();
        var key = $"verifylimit:user:{userId}";
        await db.StringIncrementAsync(key);
        await db.KeyExpireAsync(key, TimeSpan.FromMinutes(_settings.WindowMinutes));
    }

    public async Task ResetAsync(int userId)
    {
        var db = _redis.GetDatabase();
        var key = $"verifylimit:user:{userId}";
        await db.KeyDeleteAsync(key);
    }
}
