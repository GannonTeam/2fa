using Backend.Services;

namespace Backend.Tests.Fakes;

/// <summary>
/// Simple in-memory stub for <see cref="IPasskeyChallengeStore"/>.
/// No expiry logic — designed for synchronous integration tests where TTLs are irrelevant.
/// </summary>
public class FakeChallengeStore : IPasskeyChallengeStore
{
    private readonly Dictionary<string, byte[]> _store = new();

    public void StoreChallenge(string nonce, byte[] challenge, TimeSpan ttl)
    {
        _store[nonce] = challenge;
    }

    public bool TryConsumeChallenge(string nonce, out byte[] challenge)
    {
        if (_store.TryGetValue(nonce, out challenge!))
        {
            _store.Remove(nonce);
            return true;
        }
        challenge = Array.Empty<byte>();
        return false;
    }

    public void EvictExpired()
    {
        // No-op: FakeChallengeStore has no TTL logic.
    }
}
