using System.Text;
using Backend.Data;
using Backend.Services;
using Backend.Settings;
using Fido2NetLib;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? new[] { "http://localhost:3000" };

// ── CORS ──────────────────────────────────────────────────────────────────────
// Allow any origin for development (Unity desktop client does not use a browser
// but web tooling during development may require CORS headers).

builder.Services.AddCors(options => options.AddPolicy("AppPolicy", policy =>
{
    policy
        .WithOrigins(allowedOrigins)
        .AllowAnyMethod()
        .AllowAnyHeader()
        .AllowCredentials();
}));


// ── Controllers ───────────────────────────────────────────────────────────────
builder.Services.AddControllers();

// ── Database ──────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ── Email ─────────────────────────────────────────────────────────────────────
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("Email"));
builder.Services.AddScoped<IEmailService, MailKitEmailService>();

// ── Password hashing ──────────────────────────────────────────────────────────
builder.Services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();

// ── Rate limiting ─────────────────────────────────────────────────────────────
builder.Services.Configure<RateLimitSettings>(builder.Configuration.GetSection("RateLimit"));
builder.Services.Configure<VerifyRateLimitSettings>(builder.Configuration.GetSection("VerifyRateLimit"));
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
    ConnectionMultiplexer.Connect(
        builder.Configuration["Redis:ConnectionString"] ?? "localhost:6379"));
builder.Services.AddScoped<IRateLimitService, RedisRateLimitService>();
builder.Services.AddScoped<IVerifyRateLimitService, RedisVerifyRateLimitService>();

// ── 2FA code generation ───────────────────────────────────────────────────────
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ITwoFactorCodeService, TwoFactorCodeService>();

// ── JWT Authentication ────────────────────────────────────────────────────────
// Bind JwtSettings for runtime injection into controllers.
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));

// Configure the JWT Bearer middleware to read settings lazily from IOptions<JwtSettings>
// at request time. This ensures that test hosts that override Jwt:Key via UseSetting()
// are honoured — UseSetting() is called during ConfigureWebHost which runs before
// Build() but the configuration object is constructed then, so reading from IOptions
// (which resolves from the final built configuration) is the correct pattern here.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((jwtBearerOptions, jwtSettingsOptions) =>
    {
        var settings = jwtSettingsOptions.Value;
        jwtBearerOptions.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = settings.Issuer,
            ValidAudience            = settings.Audience,
            IssuerSigningKey         = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(settings.Key))
        };
    });

builder.Services.AddAuthorization();

// ── Passkey / WebAuthn (FIDO2) ────────────────────────────────────────────────
builder.Services.Configure<Fido2Settings>(builder.Configuration.GetSection("Fido2"));
builder.Services.AddSingleton<IFido2>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<Fido2Settings>>().Value;
    return new Fido2(new Fido2Configuration
    {
        ServerDomain            = settings.ServerDomain,
        ServerName              = settings.ServerName,
        Origins                 = new HashSet<string>(settings.Origins),
        TimestampDriftTolerance = settings.TimestampDriftTolerance
    });
});
builder.Services.AddSingleton<IPasskeyChallengeStore, InMemoryChallengeStore>();
builder.Services.AddHostedService<ChallengeStoreCleanupService>();

// ─────────────────────────────────────────────────────────────────────────────
var app = builder.Build();

app.UseCors("AppPolicy");

// AutoMigrate: true is convenient for single-instance dev/staging environments.
// For production, prefer an explicit migration step in the deployment pipeline
// (e.g. `dotnet ef database update`) to control timing, allow rollback, and
// avoid race conditions when multiple instances start simultaneously.
// Npgsql acquires an advisory lock during MigrateAsync, which reduces but does
// not eliminate concurrent-startup risk across all EF Core providers.
if (app.Configuration.GetValue<bool>("AutoMigrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

app.UseCors();
//app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/health", async (AppDbContext db) =>
{
    var canConnect = await db.Database.CanConnectAsync();
    return canConnect
        ? Results.Ok(new { status = "healthy", db = "reachable" })
        : Results.Problem("Database unreachable.", statusCode: 503);
});

await app.RunAsync();

public partial class Program { }
