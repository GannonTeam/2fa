using System.ComponentModel.DataAnnotations;
using Fido2NetLib;

namespace Backend.DTOs;

public class PasskeyRegisterCompleteRequest
{
    /// <summary>The nonce returned by POST /auth/passkey/register-options.</summary>
    [Required]
    public string Nonce { get; set; } = string.Empty;

    /// <summary>The raw attestation response from the authenticator.</summary>
    [Required]
    public AuthenticatorAttestationRawResponse Attestation { get; set; } = null!;
}
