using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Backend.Data;
using Backend.Models;
using Backend.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Controllers;

/// <summary>
/// Integration tests for AdminController (GET /admin/users and POST /admin/users/{id}/role).
/// Each test instance has its own CustomWebApplicationFactory with an isolated InMemory DB.
/// </summary>
public class AdminControllerTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AdminControllerTests()
    {
        _factory = new CustomWebApplicationFactory(testJwtKey: JwtTestHelper.TestKey);
        _client  = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static StringContent Json(object body)
        => new(JsonSerializer.Serialize(body),
               Encoding.UTF8,
               "application/json");

    /// <summary>
    /// Directly inserts a user into the InMemory DB (bypasses the auth flow so
    /// we can control the Role value).
    /// </summary>
    private User SeedUser(string email, string role = "regular")
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User
        {
            Email        = email,
            PasswordHash = "not-used-in-these-tests",
            Is2faEnabled = true,
            Role         = role,
            CreatedAt    = DateTime.UtcNow
        };
        db.Users.Add(user);
        db.SaveChanges();
        // Reload to get the auto-assigned Id.
        return db.Users.Single(u => u.Email == email);
    }

    /// <summary>Generates a Bearer token for the given role / user and sets it as the default header.</summary>
    private string BearerToken(string email, string role, int userId)
        => JwtTestHelper.GenerateTestToken(
               email:    email,
               role:     role,
               userId:   userId,
               key:      JwtTestHelper.TestKey,
               issuer:   "TestIssuer",
               audience: "TestAudience");

    private void SetBearer(string token)
        => _client.DefaultRequestHeaders.Authorization =
               new AuthenticationHeaderValue("Bearer", token);

    // ── GET /admin/users ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetUsers_AsAdmin_Returns200WithUserList()
    {
        var user  = SeedUser("admin-list@example.com", role: "admin");
        var token = BearerToken(user.Email, "admin", user.Id);
        SetBearer(token);

        var response = await _client.GetAsync("/admin/users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        // Must contain the seeded user's email.
        Assert.Contains("admin-list@example.com", json);

        // Must NOT expose the password hash field.
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetUsers_AsRegularUser_Returns403()
    {
        var user  = SeedUser("regular-list@example.com", role: "regular");
        var token = BearerToken(user.Email, "regular", user.Id);
        SetBearer(token);

        var response = await _client.GetAsync("/admin/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetUsers_WithoutToken_Returns401()
    {
        // Ensure no Authorization header is present.
        _client.DefaultRequestHeaders.Authorization = null;

        var response = await _client.GetAsync("/admin/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ── POST /admin/users/{id}/role ───────────────────────────────────────────

    [Fact]
    public async Task UpdateRole_AsAdmin_Returns200()
    {
        var admin   = SeedUser("admin-update@example.com", role: "admin");
        var target  = SeedUser("target-user@example.com",  role: "regular");
        var token   = BearerToken(admin.Email, "admin", admin.Id);
        SetBearer(token);

        var response = await _client.PostAsync(
            $"/admin/users/{target.Id}/role",
            Json(new { role = "admin" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify the role was persisted in the InMemory DB.
        using var scope = _factory.Services.CreateScope();
        var db          = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var updated     = db.Users.Single(u => u.Id == target.Id);
        Assert.Equal("admin", updated.Role);
    }

    [Fact]
    public async Task UpdateRole_AsRegularUser_Returns403()
    {
        var regular = SeedUser("regular-update@example.com", role: "regular");
        var target  = SeedUser("target-regular@example.com", role: "regular");
        var token   = BearerToken(regular.Email, "regular", regular.Id);
        SetBearer(token);

        var response = await _client.PostAsync(
            $"/admin/users/{target.Id}/role",
            Json(new { role = "admin" }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateRole_InvalidRoleValue_Returns400()
    {
        var admin = SeedUser("admin-badval@example.com", role: "admin");
        var token = BearerToken(admin.Email, "admin", admin.Id);
        SetBearer(token);

        var response = await _client.PostAsync(
            $"/admin/users/{admin.Id}/role",
            Json(new { role = "superuser" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateRole_NonExistentUser_Returns404()
    {
        var admin = SeedUser("admin-notfound@example.com", role: "admin");
        var token = BearerToken(admin.Email, "admin", admin.Id);
        SetBearer(token);

        var response = await _client.PostAsync(
            "/admin/users/99999/role",
            Json(new { role = "regular" }));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
