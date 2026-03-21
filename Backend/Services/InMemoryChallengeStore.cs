using System.Collections.Concurrent;

namespace Backend.Services;

/// <summary>
/// Thread-safe in-memory implementation of <see cref="IPasskeyChallengeStore"/>.
/// Expired entries are evicted lazily on <see cref="TryConsumeChallenge"/> and
/// eagerly by <see cref="ChallengeStoreCleanupService"/> on a background timer.
/// </summary>
public class InMemoryChallengeStore : IPasskeyChallengeStore
{
    private readonly ConcurrentDictionary<string, (byte[] Challenge, DateTimeOffset ExpiresAt)> _store = new();

    public void StoreChallenge(string nonce, byte[] challenge, TimeSpan ttl)
    {
        _store[nonce] = (challenge, DateTimeOffset.UtcNow.Add(ttl));
    }

    public bool TryConsumeChallenge(string nonce, out byte[] challenge)
    {
        challenge = Array.Empty<byte>();

        if (!_store.TryRemove(nonce, out var entry))
            return false;

        if (entry.ExpiresAt <= DateTimeOffset.UtcNow)
            return false;

        challenge = entry.Challenge;
        return true;
    }

    /// <summary>
    /// Removes all entries whose TTL has elapsed. Called by the background cleanup service.
    /// </summary>
    public void EvictExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var key in _store.Keys)
        {
            if (_store.TryGetValue(key, out var entry) && entry.ExpiresAt <= now)
                _store.TryRemove(key, out _);
        }
    }
}
