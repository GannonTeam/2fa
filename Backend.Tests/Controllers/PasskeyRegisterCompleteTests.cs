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
/// Integration tests for POST /auth/passkey/register-complete.
/// AC 47: Returns 400 on bad nonce; returns 200 on happy path; confirms IsPasskeyEnabled = true.
/// </summary>
public class PasskeyRegisterCompleteTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private readonly FakeChallengeStore _challengeStore;

    public PasskeyRegisterCompleteTests()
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

    private static StringContent Json(object body)
        => new(JsonSerializer.Serialize(body),
               Encoding.UTF8,
               "application/json");

    /// <summary>
    /// Builds a JSON body for register-complete with a minimal valid structure.
    /// FakeFido2 does not validate the attestation content.
    /// Byte arrays are Base64-encoded as required by System.Text.Json.
    /// </summary>
    private static StringContent BuildRegisterCompleteBody(string nonce, byte[]? userId = null)
    {
        // FakeChallenge is all zeros — encode that.
        var body = new
        {
            nonce,
            attestation = new
            {
                id         = "AQIDBA",       // Base64Url for [1,2,3,4]
                rawId      = "AQIDBA",
                type       = "public-key",
                response   = new
                {
                    attestationObject = "AQ",  // minimal stub byte
                    clientDataJSON    = "AQ"
                }
            }
        };
        return new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
    }

    [Fact]
    public async Task RegisterComplete_BadNonce_Returns400()
    {
        var response = await _client.PostAsync(
            "/auth/passkey/register-complete",
            BuildRegisterCompleteBody("invalid-nonce-that-does-not-exist"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("Invalid or expired challenge", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task RegisterComplete_ValidNonce_Returns200()
    {
        // Seed user with ID=1 (first user in InMemory DB).
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User
            {
                Email        = "reg@example.com",
                PasswordHash = "hashed",
                Is2faEnabled = true,
                CreatedAt    = DateTime.UtcNow,
                Role         = "regular"
            });
            await db.SaveChangesAsync();
        }

        // Pre-store a challenge in the fake store.
        const string nonce = "test-nonce-register-valid";
        _challengeStore.StoreChallenge(nonce, new byte[32], TimeSpan.FromMinutes(5));

        var response = await _client.PostAsync(
            "/auth/passkey/register-complete",
            BuildRegisterCompleteBody(nonce));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Passkey registered.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task RegisterComplete_ValidNonce_SetsIsPasskeyEnabledTrue()
    {
        // Seed user.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User
            {
                Email        = "regflag@example.com",
                PasswordHash = "hashed",
                Is2faEnabled = true,
                CreatedAt    = DateTime.UtcNow,
                Role         = "regular"
            });
            await db.SaveChangesAsync();
        }

        const string nonce = "test-nonce-register-flag";
        _challengeStore.StoreChallenge(nonce, new byte[32], TimeSpan.FromMinutes(5));

        var response = await _client.PostAsync(
            "/auth/passkey/register-complete",
            BuildRegisterCompleteBody(nonce));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify IsPasskeyEnabled was flipped to true.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = db.Users.First(u => u.Email == "regflag@example.com");
            Assert.True(user.IsPasskeyEnabled);
        }
    }
}
