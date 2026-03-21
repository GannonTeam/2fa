using System.ComponentModel.DataAnnotations;
using Fido2NetLib;

namespace Backend.DTOs;

public class PasskeyAssertCompleteRequest
{
    /// <summary>The nonce returned by POST /auth/passkey/assert-options.</summary>
    [Required]
    public string Nonce { get; set; } = string.Empty;

    /// <summary>The raw assertion response from the authenticator.</summary>
    [Required]
    public AuthenticatorAssertionRawResponse Assertion { get; set; } = null!;
}
