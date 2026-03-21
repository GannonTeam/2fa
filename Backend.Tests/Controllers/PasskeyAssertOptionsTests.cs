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
/// Integration tests for POST /auth/passkey/assert-options.
/// AC 48: Returns 404 for unknown email; 400 when IsPasskeyEnabled == false; 200 with nonce/options on happy path.
/// </summary>
public class PasskeyAssertOptionsTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public PasskeyAssertOptionsTests()
    {
        _factory = new CustomWebApplicationFactory(
            fido2: new FakeFido2(),
            challengeStore: new FakeChallengeStore());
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

    [Fact]
    public async Task AssertOptions_UnknownEmail_Returns404()
    {
        var response = await _client.PostAsync(
            "/auth/passkey/assert-options",
            Json(new { email = "ghost@example.com" }));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AssertOptions_PasskeyNotEnabled_Returns400()
    {
        // Seed a user without passkey enabled.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User
            {
                Email             = "nopasskey@example.com",
                PasswordHash      = "hashed",
                Is2faEnabled      = true,
                IsPasskeyEnabled  = false,
                CreatedAt         = DateTime.UtcNow,
                Role              = "regular"
            });
            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsync(
            "/auth/passkey/assert-options",
            Json(new { email = "nopasskey@example.com" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("not enabled", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task AssertOptions_PasskeyEnabled_Returns200WithNonceAndOptions()
    {
        // Seed a passkey-enabled user with one credential.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new User
            {
                Email            = "withpasskey@example.com",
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
                CredentialId = new byte[] { 1, 2, 3, 4 },
                PublicKey    = new byte[] { 5, 6, 7, 8 },
                SignCount    = 0,
                CreatedAt    = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsync(
            "/auth/passkey/assert-options",
            Json(new { email = "withpasskey@example.com" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("nonce", out var nonceProp));
        Assert.True(body.TryGetProperty("options", out _));
        Assert.False(string.IsNullOrWhiteSpace(nonceProp.GetString()));
    }
}
