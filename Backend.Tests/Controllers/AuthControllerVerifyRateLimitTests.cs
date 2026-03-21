using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Models;
using Backend.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// Integration tests for brute-force protection on POST /auth/verify-2fa.
/// Each test creates its own CustomWebApplicationFactory with a unique InMemory
/// database and the appropriate IVerifyRateLimitService stub.
/// </summary>
public class AuthControllerVerifyRateLimitTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static StringContent Json(object body)
        => new(System.Text.Json.JsonSerializer.Serialize(body),
               System.Text.Encoding.UTF8,
               "application/json");

    /// <summary>Signs up a user via HTTP and returns the user's Id from the DB.</summary>
    private static async Task<int> SignupUserAsync(
        HttpClient client,
        CustomWebApplicationFactory factory,
        string email,
        string password)
    {
        var response = await client.PostAsync("/auth/signup", Json(new { email, password }));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = db.Users.Single(u => u.Email == email.ToLowerInvariant());
        return user.Id;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test 1 — Verify rate limit exceeded returns 429
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyTwoFactor_WhenVerifyRateLimited_Returns429()
    {
        using var factory = new CustomWebApplicationFactory(
            verifyRateLimitService: new AlwaysRateLimitedVerifyService());
        using var client = factory.CreateClient();

        // Seed a user so the controller can find them and reach the rate-limit check.
        await SignupUserAsync(client, factory, "ratelimited@example.com", "Password1!");

        var response = await client.PostAsync("/auth/verify-2fa",
            Json(new { email = "ratelimited@example.com", code = "123456" }));

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test 2 — Wrong code increments the failed-attempt counter
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyTwoFactor_InvalidCode_RecordsFailedAttempt()
    {
        var countingService = new CountingVerifyRateLimitService();

        using var factory = new CustomWebApplicationFactory(
            verifyRateLimitService: countingService);
        using var client = factory.CreateClient();

        // Seed user and insert a known code; we will submit a different code.
        int userId = await SignupUserAsync(client, factory, "wrongcode@example.com", "Password1!");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.TwoFactorCodes.Add(new TwoFactorCode
            {
                UserId = userId,
                Code = "111111",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            });
            await db.SaveChangesAsync();
        }

        // Submit a different code — will be invalid.
        var response = await client.PostAsync("/auth/verify-2fa",
            Json(new { email = "wrongcode@example.com", code = "999999" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(1, countingService.RecordFailedAttemptCallCount);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test 3 — Correct code resets the counter
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyTwoFactor_ValidCode_ResetsCounter()
    {
        var countingService = new CountingVerifyRateLimitService();

        using var factory = new CustomWebApplicationFactory(
            verifyRateLimitService: countingService);
        using var client = factory.CreateClient();

        // Seed user and a valid code directly in the DB (bypasses email service).
        int userId = await SignupUserAsync(client, factory, "validcode@example.com", "Password1!");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.TwoFactorCodes.Add(new TwoFactorCode
            {
                UserId = userId,
                Code = "654321",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            });
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsync("/auth/verify-2fa",
            Json(new { email = "validcode@example.com", code = "654321" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, countingService.ResetCallCount);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Test 4 — Unknown email returns 401 before any rate-limit check
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task VerifyTwoFactor_UnknownEmail_Returns401BeforeRateLimitCheck()
    {
        // Even with AlwaysRateLimitedVerifyService injected, an unknown email must
        // return 401 (not 429), because the rate-limit check only runs after a user
        // is found — preserving user-enumeration protection.
        using var factory = new CustomWebApplicationFactory(
            verifyRateLimitService: new AlwaysRateLimitedVerifyService());
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/auth/verify-2fa",
            Json(new { email = "nobody@example.com", code = "000000" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
