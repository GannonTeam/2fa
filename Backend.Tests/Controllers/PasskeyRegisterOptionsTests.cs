using System.Net;
using System.Net.Http.Json;
using System.Text;
using Backend.Data;
using Backend.Models;
using Backend.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// Integration tests for POST /auth/passkey/register-options.
/// AC 46: Returns 404 for unknown email; returns 200 with nonce and options for known user.
/// </summary>
public class PasskeyRegisterOptionsTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public PasskeyRegisterOptionsTests()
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
        => new(System.Text.Json.JsonSerializer.Serialize(body),
               Encoding.UTF8,
               "application/json");

    [Fact]
    public async Task RegisterOptions_UnknownEmail_Returns404()
    {
        var response = await _client.PostAsync(
            "/auth/passkey/register-options",
            Json(new { email = "nobody@example.com" }));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RegisterOptions_KnownUser_Returns200WithNonceAndOptions()
    {
        // Seed a user directly into the InMemory database.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User
            {
                Email        = "passkey@example.com",
                PasswordHash = "hashed",
                Is2faEnabled = true,
                CreatedAt    = DateTime.UtcNow,
                Role         = "regular"
            });
            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsync(
            "/auth/passkey/register-options",
            Json(new { email = "passkey@example.com" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.True(body.TryGetProperty("nonce", out var nonceProp));
        Assert.True(body.TryGetProperty("options", out _));
        Assert.False(string.IsNullOrWhiteSpace(nonceProp.GetString()));
    }
}
