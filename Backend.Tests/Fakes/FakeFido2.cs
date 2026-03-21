using System.Text;
using Fido2NetLib;
using Fido2NetLib.Objects;

namespace Backend.Tests.Fakes;

/// <summary>
/// Stub implementation of <see cref="IFido2"/> for integration tests.
/// Returns predictable hard-coded values so tests do not require a real authenticator.
/// </summary>
public class FakeFido2 : IFido2
{
    /// <summary>Fixed credential ID returned by MakeNewCredentialAsync.</summary>
    public static readonly byte[] FakeCredentialId = new byte[] { 1, 2, 3, 4 };

    /// <summary>Fixed public key bytes returned by MakeNewCredentialAsync.</summary>
    public static readonly byte[] FakePublicKey = new byte[] { 5, 6, 7, 8 };

    /// <summary>Fixed challenge bytes returned by RequestNewCredential and GetAssertionOptions.</summary>
    public static readonly byte[] FakeChallenge = new byte[32];

    public CredentialCreateOptions RequestNewCredential(
        Fido2User user,
        List<PublicKeyCredentialDescriptor> excludeCredentials,
        AuthenticationExtensionsClientInputs? extensions = null)
    {
        return new CredentialCreateOptions
        {
            Challenge = FakeChallenge,
            User      = user
        };
    }

    public CredentialCreateOptions RequestNewCredential(
        Fido2User user,
        List<PublicKeyCredentialDescriptor> excludeCredentials,
        AuthenticatorSelection authenticatorSelection,
        AttestationConveyancePreference attestationPreference,
        AuthenticationExtensionsClientInputs? extensions = null)
    {
        return new CredentialCreateOptions
        {
            Challenge              = FakeChallenge,
            User                   = user,
            AuthenticatorSelection = authenticatorSelection
        };
    }

    public Task<Fido2.CredentialMakeResult> MakeNewCredentialAsync(
        AuthenticatorAttestationRawResponse attestationResponse,
        CredentialCreateOptions origChallenge,
        IsCredentialIdUniqueToUserAsyncDelegate isCredentialIdUniqueToUser,
        byte[]? requestTokenBindingId = null,
        CancellationToken cancellationToken = default)
    {
        var user = origChallenge.User ?? new Fido2User
        {
            Id          = Encoding.UTF8.GetBytes("1"),
            Name        = "test@example.com",
            DisplayName = "test@example.com"
        };

        var success = new AttestationVerificationSuccess
        {
            CredentialId = FakeCredentialId,
            PublicKey    = FakePublicKey,
            Counter      = 0,
            Aaguid       = Guid.Empty,
            User         = user,
            Status       = "ok",
            ErrorMessage = string.Empty
        };

        var result = new Fido2.CredentialMakeResult(status: "ok", errorMessage: null, result: success);
        return Task.FromResult(result);
    }

    public AssertionOptions GetAssertionOptions(
        IEnumerable<PublicKeyCredentialDescriptor> allowedCredentials,
        UserVerificationRequirement? userVerification,
        AuthenticationExtensionsClientInputs? extensions = null)
    {
        return new AssertionOptions
        {
            Challenge = FakeChallenge
        };
    }

    public Task<AssertionVerificationResult> MakeAssertionAsync(
        AuthenticatorAssertionRawResponse assertionResponse,
        AssertionOptions originalOptions,
        byte[] storedPublicKey,
        uint storedSignatureCounter,
        IsUserHandleOwnerOfCredentialIdAsync isUserHandleOwnerOfCredentialIdCallback,
        byte[]? requestTokenBindingId = null,
        CancellationToken cancellationToken = default)
    {
        var result = new AssertionVerificationResult
        {
            Status       = "ok",
            ErrorMessage = string.Empty,
            Counter      = storedSignatureCounter + 1,
            CredentialId = assertionResponse.Id ?? FakeCredentialId
        };
        return Task.FromResult(result);
    }
}
