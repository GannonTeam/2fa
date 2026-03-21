using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Backend.Data;
using Backend.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// Integration tests verifying JWT issuance on successful 2FA verification
/// and Bearer-token enforcement on the protected account endpoints.
/// </summary>
public class AuthControllerJwtTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AuthControllerJwtTests()
    {
        _factory = new CustomWebApplicationFactory(testJwtKey: JwtTestHelper.TestKey);
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static StringContent Json(object body)
        => new(JsonSerializer.Serialize(body),
               System.Text.Encoding.UTF8,
               "application/json");

    private async Task SignupAsync(string email, string password)
    {
        var r = await _client.PostAsync("/auth/signup", Json(new { email, password }));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    private async Task LoginAsync(string email, string password)
    {
        var r = await _client.PostAsync("/auth/login", Json(new { email, password }));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    /// <summary>
    /// Completes signup + login + verify-2fa and returns the issued JWT string.
    /// </summary>
    private async Task<string> SignupLoginVerifyAsync(string email, string password)
    {
        await SignupAsync(email, password);
        await LoginAsync(email, password);

        // Read the 2FA code directly from the InMemory database.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = db.Users.Single(u => u.Email == email.ToLowerInvariant());
        var codeRecord = db.TwoFactorCodes.Single(t => t.UserId == user.Id);

        var verifyResponse = await _client.PostAsync("/auth/verify-2fa",
            Json(new { email, code = codeRecord.Code }));

        Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);

        var body = await verifyResponse.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("token").GetString()!;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Token issuance
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyTwoFactor_ValidCode_ReturnsTokenInBody()
    {
        await SignupAsync("jwt-token@example.com", "Password1!");
        await LoginAsync("jwt-token@example.com", "Password1!");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = db.Users.Single(u => u.Email == "jwt-token@example.com");
        var codeRecord = db.TwoFactorCodes.Single(t => t.UserId == user.Id);

        var response = await _client.PostAsync("/auth/verify-2fa",
            Json(new { email = "jwt-token@example.com", code = codeRecord.Code }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.TryGetProperty("token", out var tokenProp),
            "Response body must contain a 'token' key.");
        Assert.False(string.IsNullOrWhiteSpace(tokenProp.GetString()),
            "Token value must be non-empty.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Protected endpoints — unauthenticated requests
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateAccount_WithoutToken_Returns401()
    {
        var response = await _client.PutAsync("/auth/account",
            Json(new { currentPassword = "Password1!", newPassword = "NewPassword2!" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DeleteAccount_WithoutToken_Returns401()
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, "/auth/account")
        {
            Content = Json(new { currentPassword = "Password1!" })
        };
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Protected endpoints — authenticated requests
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateAccount_WithValidToken_Returns200()
    {
        var token = await SignupLoginVerifyAsync("jwt-update@example.com", "Password1!");

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.PutAsync("/auth/account",
            Json(new { currentPassword = "Password1!", newPassword = "NewPassword2!" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DeleteAccount_WithValidToken_Returns200()
    {
        var token = await SignupLoginVerifyAsync("jwt-delete@example.com", "Password1!");

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var request = new HttpRequestMessage(HttpMethod.Delete, "/auth/account")
        {
            Content = Json(new { currentPassword = "Password1!" })
        };
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
