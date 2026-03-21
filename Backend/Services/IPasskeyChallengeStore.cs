namespace Backend.Services;

/// <summary>
/// Server-side one-time challenge store for WebAuthn/FIDO2 ceremony sessions.
/// Each challenge is keyed on a server-generated nonce and consumed at most once.
/// </summary>
public interface IPasskeyChallengeStore
{
    /// <summary>
    /// Stores a challenge keyed on <paramref name="nonce"/> with the given <paramref name="ttl"/>.
    /// </summary>
    void StoreChallenge(string nonce, byte[] challenge, TimeSpan ttl);

    /// <summary>
    /// Retrieves and immediately deletes the challenge for <paramref name="nonce"/>.
    /// Returns <c>false</c> if the nonce is missing or the entry has expired.
    /// </summary>
    bool TryConsumeChallenge(string nonce, out byte[] challenge);

    /// <summary>
    /// Removes all entries whose TTL has elapsed. Called periodically by the background cleanup service.
    /// </summary>
    void EvictExpired();
}
