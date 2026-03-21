using System.Net;
using System.Text;
using Backend.Data;
using Backend.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// Integration tests for the passkey branch in POST /auth/login.
/// AC 50: Users with IsPasskeyEnabled=true receive 400; users without continue the normal flow.
/// </summary>
public class AuthControllerLoginPasskeyBranchTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AuthControllerLoginPasskeyBranchTests()
    {
        _factory = new CustomWebApplicationFactory();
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
    public async Task Login_PasskeyEnabledUser_Returns400WithRedirectMessage()
    {
        // Seed a user with IsPasskeyEnabled = true directly into the InMemory DB.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new User
            {
                Email            = "passkey-user@example.com",
                PasswordHash     = "hashed",
                Is2faEnabled     = true,
                IsPasskeyEnabled = true,
                CreatedAt        = DateTime.UtcNow,
                Role             = "regular"
            });
            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsync("/auth/login",
            Json(new { email = "passkey-user@example.com", password = "anypassword" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("passkey", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_NonPasskeyUser_ContinuesToStandardFlow()
    {
        // Sign up a regular (non-passkey) user via the API so the password is properly hashed.
        await _client.PostAsync("/auth/signup",
            Json(new { email = "normal-user@example.com", password = "Password1!" }));

        var response = await _client.PostAsync("/auth/login",
            Json(new { email = "normal-user@example.com", password = "Password1!" }));

        // The standard flow completes: 200 (2FA code sent) — not 400.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
