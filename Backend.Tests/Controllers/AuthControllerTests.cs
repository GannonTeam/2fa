using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Backend.Data;
using Backend.Models;
using Backend.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// HTTP-layer integration tests for AuthController.
/// Each test class creates its own CustomWebApplicationFactory with a unique
/// InMemory database to prevent cross-test state pollution.
/// </summary>
public class AuthControllerTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AuthControllerTests()
    {
        _factory = new CustomWebApplicationFactory();
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static StringContent Json(object body)
        => new(System.Text.Json.JsonSerializer.Serialize(body),
               System.Text.Encoding.UTF8,
               "application/json");

    /// <summary>Signs up a user and returns the response.</summary>
    private async Task<HttpResponseMessage> SignupUserAsync(string email, string password)
        => await _client.PostAsync("/auth/signup", Json(new { email, password }));

    // ─────────────────────────────────────────────────────────────────────────
    // Signup
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Signup_ValidInput_Returns201()
    {
        var response = await _client.PostAsync("/auth/signup",
            Json(new { email = "alice@example.com", password = "Password1!" }));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Signup_DuplicateEmail_Returns409()
    {
        await SignupUserAsync("bob@example.com", "Password1!");

        var response = await _client.PostAsync("/auth/signup",
            Json(new { email = "bob@example.com", password = "AnotherPass2!" }));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Login
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Login_ValidCredentials_Returns200()
    {
        await SignupUserAsync("carol@example.com", "Password1!");

        var response = await _client.PostAsync("/auth/login",
            Json(new { email = "carol@example.com", password = "Password1!" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        await SignupUserAsync("dave@example.com", "Password1!");

        var response = await _client.PostAsync("/auth/login",
            Json(new { email = "dave@example.com", password = "WrongPassword!" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_UnknownEmail_Returns401()
    {
        // No user with this email is seeded — controller returns 401 before
        // even reaching the rate-limit check.
        var response = await _client.PostAsync("/auth/login",
            Json(new { email = "nobody@example.com", password = "Password1!" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_RateLimited_Returns429()
    {
        // A separate factory wired with AlwaysRateLimitedService.
        // The user must exist — Login returns 401 for unknown email before
        // reaching the rate-limit check (see AuthController line 76-79).
        using var rateLimitedFactory = new CustomWebApplicationFactory(
            rateLimitService: new AlwaysRateLimitedService());
        using var rateLimitedClient = rateLimitedFactory.CreateClient();

        // Seed the user via signup (uses the same InMemory DB through this factory's client).
        await rateLimitedClient.PostAsync("/auth/signup",
            Json(new { email = "eve@example.com", password = "Password1!" }));

        var response = await rateLimitedClient.PostAsync("/auth/login",
            Json(new { email = "eve@example.com", password = "Password1!" }));

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Verify 2FA
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyTwoFactor_ValidCode_Returns200()
    {
        // Signup and login to create the user and generate a 2FA code in the DB.
        await SignupUserAsync("frank@example.com", "Password1!");
        await _client.PostAsync("/auth/login",
            Json(new { email = "frank@example.com", password = "Password1!" }));

        // Retrieve the code directly from the InMemory database.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = db.Users.Single(u => u.Email == "frank@example.com");
        var codeRecord = db.TwoFactorCodes.Single(t => t.UserId == user.Id);

        var response = await _client.PostAsync("/auth/verify-2fa",
            Json(new { email = "frank@example.com", code = codeRecord.Code }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task VerifyTwoFactor_WrongCode_Returns401()
    {
        // Signup without going through Login so no real code is generated.
        // Insert a known code directly, then submit a different valid-format code.
        await SignupUserAsync("grace@example.com", "Password1!");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = db.Users.Single(u => u.Email == "grace@example.com");

        // Insert code "111111"; we will submit "222222" — a different valid code.
        db.TwoFactorCodes.Add(new TwoFactorCode
        {
            UserId = user.Id,
            Code = "111111",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        });
        await db.SaveChangesAsync();

        var response = await _client.PostAsync("/auth/verify-2fa",
            Json(new { email = "grace@example.com", code = "222222" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task VerifyTwoFactor_ExpiredCode_Returns401()
    {
        await SignupUserAsync("heidi@example.com", "Password1!");

        // Insert an expired TwoFactorCode directly — do not go through Login
        // because Login would create a valid (non-expired) code instead.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = db.Users.Single(u => u.Email == "heidi@example.com");

        db.TwoFactorCodes.Add(new TwoFactorCode
        {
            UserId = user.Id,
            Code = "123456",
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1)  // already expired
        });
        await db.SaveChangesAsync();

        var response = await _client.PostAsync("/auth/verify-2fa",
            Json(new { email = "heidi@example.com", code = "123456" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Forgot Password
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ForgotPassword_RegisteredEmail_Returns200()
    {
        await SignupUserAsync("ivan@example.com", "Password1!");

        var response = await _client.PostAsync("/auth/forgot-password",
            Json(new { email = "ivan@example.com" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_UnregisteredEmail_Returns200()
    {
        // No email enumeration — always returns 200 regardless of whether
        // the email is registered.
        var response = await _client.PostAsync("/auth/forgot-password",
            Json(new { email = "nobody@example.com" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_SmtpThrows_Returns200NoException()
    {
        // Use a factory wired with a throwing email service.
        // ForgotPassword swallows SMTP exceptions and always returns 200.
        using var throwingFactory = new CustomWebApplicationFactory(
            emailService: new ThrowingPasswordResetEmailService());
        using var throwingClient = throwingFactory.CreateClient();

        await throwingClient.PostAsync("/auth/signup",
            Json(new { email = "judy@example.com", password = "Password1!" }));

        var response = await throwingClient.PostAsync("/auth/forgot-password",
            Json(new { email = "judy@example.com" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Reset Password
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ResetPassword_ValidToken_Returns200()
    {
        // Use a CapturingEmailService so we can read the plain-text token that
        // the controller "sent" by email — the DB now stores only the hash.
        var capturingEmail = new CapturingEmailService();
        using var factory  = new CustomWebApplicationFactory(emailService: capturingEmail);
        using var client   = factory.CreateClient();

        await client.PostAsync("/auth/signup",
            Json(new { email = "karl@example.com", password = "Password1!" }));
        await client.PostAsync("/auth/forgot-password",
            Json(new { email = "karl@example.com" }));

        var response = await client.PostAsync("/auth/reset-password",
            Json(new { token = capturingEmail.LastPasswordResetToken,
                       newPassword = "NewPassword2!" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_ExpiredToken_Returns400()
    {
        await SignupUserAsync("laura@example.com", "Password1!");

        // Insert an expired token directly into the InMemory DB.
        // The handler hashes the incoming token before lookup, so the stored
        // value must be the SHA-256 hash of the string we will submit.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = db.Users.Single(u => u.Email == "laura@example.com");

        string rawToken   = "expired-test-token-laura";
        string storedHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)))
            .ToLowerInvariant();

        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId    = user.Id,
            Token     = storedHash,
            ExpiresAt = DateTime.UtcNow.AddHours(-1)  // already expired
        });
        await db.SaveChangesAsync();

        var response = await _client.PostAsync("/auth/reset-password",
            Json(new { token = rawToken, newPassword = "NewPassword2!" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
