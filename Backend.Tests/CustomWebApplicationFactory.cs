using Backend.Data;
using Backend.Services;
using Backend.Tests.Fakes;
using Backend.Tests.Helpers;
using Fido2NetLib;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Backend.Tests;

/// <summary>
/// Shared test host for AuthController integration tests.
/// Replaces:
///   - EF Core Npgsql provider with InMemory (unique DB name per factory instance)
///   - IEmailService with the provided stub (default: NoOpEmailService)
///   - IRateLimitService with the provided stub (default: AlwaysAllowRateLimitService)
///   - IVerifyRateLimitService with the provided stub (default: AlwaysAllowVerifyRateLimitService)
///   - IConnectionMultiplexer with a no-op mock to avoid Redis connection attempts
///   - IFido2 with the provided stub (default: FakeFido2)
///   - IPasskeyChallengeStore with the provided stub (default: FakeChallengeStore)
/// IPasswordHasher is NOT replaced — the real BcryptPasswordHasher is used.
/// Always injects a JWT key so the JWT middleware never receives a zero-length key.
/// When testJwtKey is provided, that exact key, issuer, and audience are used so
/// that test-generated tokens are verifiable by the test host. When testJwtKey is
/// omitted, JwtTestHelper.TestKey is used as a safe fallback so that factories
/// used by tests that do not exercise protected endpoints still start cleanly.
/// AutoMigrate is always forced to false so the InMemory provider is never asked
/// to run EF Core migrations (which would throw InvalidOperationException).
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly IRateLimitService _rateLimitService;
    private readonly IEmailService _emailService;
    private readonly IVerifyRateLimitService _verifyRateLimitService;
    private readonly string _testJwtKey;
    private readonly IFido2 _fido2;
    private readonly IPasskeyChallengeStore _challengeStore;

    public CustomWebApplicationFactory(
        IRateLimitService? rateLimitService = null,
        IEmailService? emailService = null,
        IVerifyRateLimitService? verifyRateLimitService = null,
        string? testJwtKey = null,
        IFido2? fido2 = null,
        IPasskeyChallengeStore? challengeStore = null)
    {
        _rateLimitService = rateLimitService ?? new AlwaysAllowRateLimitService();
        _emailService = emailService ?? new NoOpEmailService();
        _verifyRateLimitService = verifyRateLimitService ?? new AlwaysAllowVerifyRateLimitService();
        // Always use a non-empty key so SymmetricSecurityKey never receives a
        // zero-length byte array, which causes a runtime exception on first request.
        _testJwtKey = testJwtKey ?? JwtTestHelper.TestKey;
        _fido2 = fido2 ?? new FakeFido2();
        _challengeStore = challengeStore ?? new FakeChallengeStore();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Suppress auto-migration: the InMemory provider does not support MigrateAsync
        // and would throw InvalidOperationException if AutoMigrate were true.
        builder.UseSetting("AutoMigrate", "false");

        // Always override JWT settings so the middleware has a valid key regardless
        // of what appsettings.json contains.
        builder.UseSetting("Jwt:Key", _testJwtKey);
        builder.UseSetting("Jwt:Issuer", "TestIssuer");
        builder.UseSetting("Jwt:Audience", "TestAudience");
        builder.UseSetting("Jwt:ExpiryMinutes", "60");

        builder.ConfigureServices(services =>
        {
            // ── Replace EF Core Npgsql with InMemory ──────────────────────────
            var dbDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (dbDescriptor != null)
                services.Remove(dbDescriptor);

            // Use a unique DB name per factory instance to prevent cross-test pollution.
            var dbName = "TestDb_" + Guid.NewGuid();
            services.AddDbContext<AppDbContext>(options =>
                options.UseInMemoryDatabase(dbName));

            // ── Replace IConnectionMultiplexer (Redis) with a no-op ───────────
            var redisDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IConnectionMultiplexer));
            if (redisDescriptor != null)
                services.Remove(redisDescriptor);

            var mockMultiplexer = new Moq.Mock<IConnectionMultiplexer>();
            services.AddSingleton<IConnectionMultiplexer>(mockMultiplexer.Object);

            // ── Replace IEmailService with the provided stub ──────────────────
            var emailDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IEmailService));
            if (emailDescriptor != null)
                services.Remove(emailDescriptor);

            services.AddScoped<IEmailService>(_ => _emailService);

            // ── Replace IRateLimitService with the provided stub ──────────────
            var rateLimitDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IRateLimitService));
            if (rateLimitDescriptor != null)
                services.Remove(rateLimitDescriptor);

            services.AddScoped<IRateLimitService>(_ => _rateLimitService);

            // ── Replace IVerifyRateLimitService with the provided stub ─────────
            var verifyRateLimitDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IVerifyRateLimitService));
            if (verifyRateLimitDescriptor != null)
                services.Remove(verifyRateLimitDescriptor);

            services.AddScoped<IVerifyRateLimitService>(_ => _verifyRateLimitService);

            // ── Replace IFido2 with the provided stub ─────────────────────────
            var fido2Descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IFido2));
            if (fido2Descriptor != null)
                services.Remove(fido2Descriptor);

            services.AddSingleton<IFido2>(_ => _fido2);

            // ── Replace IPasskeyChallengeStore with the provided stub ──────────
            var challengeStoreDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IPasskeyChallengeStore));
            if (challengeStoreDescriptor != null)
                services.Remove(challengeStoreDescriptor);

            services.AddSingleton<IPasskeyChallengeStore>(_ => _challengeStore);
        });
    }
}
