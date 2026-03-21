using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Backend.Data;
using Backend.Models;
using Backend.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// Integration tests for POST /auth/passkey/assert-complete.
/// AC 49: Returns 400 on bad nonce; 400 on unknown credential; 200 on happy path; confirms SignCount updated.
/// </summary>
public class PasskeyAssertCompleteTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private readonly FakeChallengeStore _challengeStore;

    public PasskeyAssertCompleteTests()
    {
        _challengeStore = new FakeChallengeStore();
        _factory = new CustomWebApplicationFactory(
            fido2: new FakeFido2(),
            challengeStore: _challengeStore);
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    /// <summary>
    /// FakeCredentialId is [1,2,3,4] — Base64Url encodes to "AQIDBA".
    /// The assertion request must carry this as the credential Id so the controller
    /// can look it up via SequenceEqual in the InMemory provider.
    /// </summary>
    private static StringContent BuildAssertCompleteBody(string nonce, string credentialIdBase64 = "AQIDBA")
    {
        var body = new
        {
            nonce,
            assertion = new
            {
                id       = credentialIdBase64,
                rawId    = credentialIdBase64,
                type     = "public-key",
                response = new
                {
                    authenticatorData = "AQ",
                    signature         = "AQ",
                    clientDataJSON    = "AQ",
                    // UserHandle = UTF-8 bytes of "1" = [49] = Base64 "MQ=="
                    userHandle        = "MQ"
                }
            }
        };
        return new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
    }

    [Fact]
    public async Task AssertComplete_BadNonce_Returns400()
    {
        var response = await _client.PostAsync(
            "/auth/passkey/assert-complete",
            BuildAssertCompleteBody("no-such-nonce"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("Invalid or expired challenge", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task AssertComplete_UnknownCredential_Returns400()
    {
        // Store a valid nonce but use a credential ID that doesn't exist.
        const string nonce = "assert-complete-unknown-cred";
        _challengeStore.StoreChallenge(nonce, new byte[32], TimeSpan.FromMinutes(5));

        // credentialId AAAA = bytes [0,0,0] — not seeded in DB
        var response = await _client.PostAsync(
            "/auth/passkey/assert-complete",
            BuildAssertCompleteBody(nonce, "AAAA"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("Credential not found", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task AssertComplete_ValidRequest_Returns200()
    {
        // Seed a passkey-enabled user with a credential matching FakeCredentialId.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new User
            {
                Email            = "assertok@example.com",
                PasswordHash     = "hashed",
                Is2faEnabled     = true,
                IsPasskeyEnabled = true,
                CreatedAt        = DateTime.UtcNow,
                Role             = "regular"
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            db.PasskeyCredentials.Add(new PasskeyCredential
            {
                UserId       = user.Id,
                CredentialId = FakeFido2.FakeCredentialId,
                PublicKey    = FakeFido2.FakePublicKey,
                SignCount    = 0,
                CreatedAt    = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        const string nonce = "assert-complete-valid";
        _challengeStore.StoreChallenge(nonce, new byte[32], TimeSpan.FromMinutes(5));

        var response = await _client.PostAsync(
            "/auth/passkey/assert-complete",
            BuildAssertCompleteBody(nonce));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Passkey authentication successful.", body.GetProperty("message").GetString());
        Assert.Equal("assertok@example.com", body.GetProperty("email").GetString());
    }

    [Fact]
    public async Task AssertComplete_ValidRequest_UpdatesSignCount()
    {
        // Seed a passkey-enabled user with a credential and SignCount = 0.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new User
            {
                Email            = "signcount@example.com",
                PasswordHash     = "hashed",
                Is2faEnabled     = true,
                IsPasskeyEnabled = true,
                CreatedAt        = DateTime.UtcNow,
                Role             = "regular"
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            db.PasskeyCredentials.Add(new PasskeyCredential
            {
                UserId       = user.Id,
                CredentialId = FakeFido2.FakeCredentialId,
                PublicKey    = FakeFido2.FakePublicKey,
                SignCount    = 0,
                CreatedAt    = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        const string nonce = "assert-complete-signcount";
        _challengeStore.StoreChallenge(nonce, new byte[32], TimeSpan.FromMinutes(5));

        var response = await _client.PostAsync(
            "/auth/passkey/assert-complete",
            BuildAssertCompleteBody(nonce));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // FakeFido2.MakeAssertionAsync returns Counter = storedSignatureCounter + 1 = 1.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var credential = db.PasskeyCredentials
                .First(c => c.CredentialId == FakeFido2.FakeCredentialId);
            Assert.Equal(1u, credential.SignCount);
        }
    }
}
