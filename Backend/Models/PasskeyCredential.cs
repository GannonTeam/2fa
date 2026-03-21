namespace Backend.Models;

/// <summary>
/// Scaffold entity for WebAuthn/FIDO2 passkey credential storage.
/// Populated by GH-18; actual passkey assertion logic deferred to a future ticket.
/// </summary>
public class PasskeyCredential
{
    public int Id { get; set; }

    public int UserId { get; set; }

    /// <summary>Navigation property back to the owning user.</summary>
    public User User { get; set; } = null!;

    /// <summary>WebAuthn credential ID (raw bytes from the authenticator).</summary>
    public byte[] CredentialId { get; set; } = [];

    /// <summary>COSE-encoded public key bytes returned during registration.</summary>
    public byte[] PublicKey { get; set; } = [];

    /// <summary>Authenticator signature counter. Increments on each assertion.</summary>
    public uint SignCount { get; set; } = 0;

    /// <summary>Authenticator AAGUID in hex string form (nullable — not all authenticators provide it).</summary>
    public string? AaguidHex { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastUsedAt { get; set; }
}
