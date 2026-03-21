using System.Net;
using System.Net.Http.Headers;
using Backend.Data;
using Backend.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// HTTP-layer integration tests for the PUT /auth/account and DELETE /auth/account
/// endpoints added by GH-19. Each test creates its own factory instance with a
/// unique InMemory database to prevent cross-test state pollution.
/// </summary>
public class AuthControllerAccountTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AuthControllerAccountTests()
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
        => new(System.Text.Json.JsonSerializer.Serialize(body),
               System.Text.Encoding.UTF8,
               "application/json");

    /// <summary>Signs up a user and asserts 201 so callers can trust the user exists.</summary>
    private async Task SignupUserAsync(string email, string password)
    {
        var response = await _client.PostAsync("/auth/signup", Json(new { email, password }));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>
    /// Signs up a user, reads their ID from the InMemory DB, and returns a
    /// valid Bearer token for that user.
    /// </summary>
    private async Task<string> SignupAndGetTokenAsync(string email, string password)
    {
        await SignupUserAsync(email, password);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = db.Users.Single(u => u.Email == email.ToLowerInvariant());

        return JwtTestHelper.GenerateTestToken(
            email:    user.Email,
            role:     user.Role,
            userId:   user.Id,
            key:      JwtTestHelper.TestKey,
            issuer:   "TestIssuer",
            audience: "TestAudience");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PUT /auth/account
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateAccount_ValidEmailUpdate_Returns200AndEmailChanged()
    {
        var token = await SignupAndGetTokenAsync("update-email@example.com", "Password1!");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.PutAsync("/auth/account", Json(new
        {
            currentPassword = "Password1!",
            newEmail = "updated-email@example.com"
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify the email was actually changed in the database.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(db.Users.Any(u => u.Email == "updated-email@example.com"),
            "Updated email should exist in the database.");
        Assert.False(db.Users.Any(u => u.Email == "update-email@example.com"),
            "Old email should no longer exist in the database.");
    }

    [Fact]
    public async Task UpdateAccount_ValidPasswordUpdate_Returns200AndHashChanged()
    {
        var token = await SignupAndGetTokenAsync("update-password@example.com", "OldPassword1!");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        // Record the original hash.
        using var scopeBefore = _factory.Services.CreateScope();
        var dbBefore = scopeBefore.ServiceProvider.GetRequiredService<AppDbContext>();
        var originalHash = dbBefore.Users.Single(u => u.Email == "update-password@example.com").PasswordHash;

        var response = await _client.PutAsync("/auth/account", Json(new
        {
            currentPassword = "OldPassword1!",
            newPassword = "NewPassword2!"
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify the password hash has changed.
        using var scopeAfter = _factory.Services.CreateScope();
        var dbAfter = scopeAfter.ServiceProvider.GetRequiredService<AppDbContext>();
        var updatedHash = dbAfter.Users.Single(u => u.Email == "update-password@example.com").PasswordHash;
        Assert.NotEqual(originalHash, updatedHash);
    }

    [Fact]
    public async Task UpdateAccount_WrongCurrentPassword_Returns401()
    {
        var token = await SignupAndGetTokenAsync("update-wrong-pw@example.com", "Password1!");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.PutAsync("/auth/account", Json(new
        {
            currentPassword = "WrongPassword!",
            newPassword = "NewPassword2!"
        }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UpdateAccount_NewEmailAlreadyTaken_Returns409()
    {
        // Create two separate users and get a token for user-a.
        var token = await SignupAndGetTokenAsync("user-a@example.com", "Password1!");
        await SignupUserAsync("user-b@example.com", "Password1!");

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        // Try to change user-a's email to user-b's email.
        var response = await _client.PutAsync("/auth/account", Json(new
        {
            currentPassword = "Password1!",
            newEmail = "user-b@example.com"
        }));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task UpdateAccount_NeitherNewEmailNorNewPassword_Returns400()
    {
        var token = await SignupAndGetTokenAsync("update-nothing@example.com", "Password1!");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.PutAsync("/auth/account", Json(new
        {
            currentPassword = "Password1!"
            // newEmail and newPassword intentionally omitted
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DELETE /auth/account
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task DeleteAccount_ValidCredentials_Returns200AndUserGone()
    {
        var token = await SignupAndGetTokenAsync("delete-me@example.com", "Password1!");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var request = new HttpRequestMessage(HttpMethod.Delete, "/auth/account")
        {
            Content = Json(new
            {
                currentPassword = "Password1!"
            })
        };
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify the user row is gone from the database.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(db.Users.Any(u => u.Email == "delete-me@example.com"),
            "User row should be absent after deletion.");
    }

    [Fact]
    public async Task DeleteAccount_WrongCurrentPassword_Returns401()
    {
        var token = await SignupAndGetTokenAsync("delete-wrong-pw@example.com", "Password1!");
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var request = new HttpRequestMessage(HttpMethod.Delete, "/auth/account")
        {
            Content = Json(new
            {
                currentPassword = "WrongPassword!"
            })
        };
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
