using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Backend.Data;
using Backend.DTOs;
using Backend.Models;
using Backend.Services;
using Backend.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IOptions<JwtSettings> _jwtSettings;
    private readonly IRateLimitService _rateLimitService;
    private readonly IVerifyRateLimitService _verifyRateLimitService;
    private readonly IEmailService _emailService;
    private readonly ITwoFactorCodeService _twoFactorCodeService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        AppDbContext db,
        IPasswordHasher hasher,
        IOptions<JwtSettings> jwtSettings,
        IRateLimitService rateLimitService,
        IVerifyRateLimitService verifyRateLimitService,
        IEmailService emailService,
        ITwoFactorCodeService twoFactorCodeService,
        ILogger<AuthController> logger)
    {
        _db = db;
        _hasher = hasher;
        _jwtSettings = jwtSettings;
        _rateLimitService = rateLimitService;
        _verifyRateLimitService = verifyRateLimitService;
        _emailService = emailService;
        _twoFactorCodeService = twoFactorCodeService;
        _logger = logger;
    }

    // POST /auth/signup
    [HttpPost("signup")]
    public async Task<IActionResult> Signup([FromBody] SignupRequest request)
    {
        var email = request.Email.ToLowerInvariant();

        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (existing != null)
        {
            return Conflict(new { error = "Email already registered." });
        }

        var passwordHash = _hasher.Hash(request.Password);

        var user = new User
        {
            Email = email,
            PasswordHash = passwordHash,
            Is2faEnabled = true,
            CreatedAt = DateTime.UtcNow,
            Role = "regular"
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return StatusCode(201, new { message = "User registered successfully." });
    }

    // POST /auth/login
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var email = request.Email.ToLowerInvariant();

        // Step 1: Look up user by email.
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null)
        {
            return Unauthorized(new { error = "Invalid credentials." });
        }

        // GH-26: If the user has a registered passkey, passkey authentication is handled via
        // POST /auth/passkey/assert-options and POST /auth/passkey/assert-complete.
        // The standard password + 2FA flow continues below for non-passkey users.
        if (user.IsPasskeyEnabled)
        {
            return BadRequest(new { error = "This account uses passkey authentication. Use POST /auth/passkey/assert-options to begin." });
        }

        // Step 2: Check rate limit before verifying credentials.
        bool isLimited = await _rateLimitService.IsRateLimitedAsync(user.Id);
        if (isLimited)
        {
            return StatusCode(429, new { error = "Too many failed login attempts. Please try again later." });
        }

        // Step 3: Verify password.
        bool passwordValid = _hasher.Verify(request.Password, user.PasswordHash);
        if (!passwordValid)
        {
            await _rateLimitService.RecordFailedAttemptAsync(
                user.Id,
                HttpContext.Connection.RemoteIpAddress?.ToString());
            return Unauthorized(new { error = "Invalid credentials." });
        }

        // Step 3.5: Check for trusted device (Remember Me)
        _logger.LogInformation("Checking if device is trusted for user {Email}", user.Email);
        if (IsDeviceTrusted(user))
        {
            _logger.LogInformation("Device IS trusted for user {Email}. Bypassing 2FA.", user.Email);
            var tokenString = GenerateJwtToken(user);
            // IRateLimitService does not have ResetAsync, but we can assume login success is handled
            return Ok(new { token = tokenString, message = "Logged in from trusted device." });
        }
        _logger.LogInformation("Device NOT trusted for user {Email}. Proceeding to 2FA.", user.Email);

        // Step 4: Generate and store a 6-digit 2FA code via service.
        string codeStr = await _twoFactorCodeService.GenerateAndStoreAsync(user.Id);

        // Step 5: Send 2FA code via email.
        try
        {
            await _emailService.SendTwoFactorCodeAsync(user.Email, codeStr);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send 2FA email to {Email}", user.Email);
            return StatusCode(500, new { error = "Failed to send 2FA email." });
        }

        return Ok(new { message = "2FA code sent. Please check your email." });
    }

    // POST /auth/verify-2fa
    [HttpPost("verify-2fa")]
    public async Task<IActionResult> VerifyTwoFactor([FromBody] VerifyTwoFactorRequest request)
    {
        var email = request.Email.ToLowerInvariant();

        // Step 1: Look up user by email. Unknown email returns 401 before any rate-limit check
        // to preserve user-enumeration protection.
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null)
        {
            return Unauthorized(new { error = "Invalid or expired 2FA code." });
        }

        // Step 2: Check the verify rate limit before attempting code validation.
        bool isVerifyLimited = await _verifyRateLimitService.IsRateLimitedAsync(user.Id);
        if (isVerifyLimited)
            return StatusCode(429, new { error = "Too many failed verification attempts. Please request a new code." });

        // Step 3: Validate and consume the 2FA code.
        bool valid = await _twoFactorCodeService.ValidateAndConsumeAsync(user.Id, request.Code);
        if (!valid)
        {
            await _verifyRateLimitService.RecordFailedAttemptAsync(user.Id);
            return Unauthorized(new { error = "Invalid or expired 2FA code." });
        }

        // Step 4: Issue a JWT session token now that 2FA is verified.
        await _verifyRateLimitService.ResetAsync(user.Id);
        var tokenString = GenerateJwtToken(user);

        _logger.LogInformation("Verifying 2FA for user {Email}. RememberMe is {RememberMe}", user.Email, request.RememberMe);

        if (request.RememberMe)
        {
            _logger.LogInformation("Setting trusted_device cookie for user {Email}", user.Email);
            var trustedToken = GenerateTrustedDeviceToken(user);
            var cookieOptions = new CookieOptions
            {
                HttpOnly = true,
                Secure = true, // Use true for production HTTPS
                SameSite = SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddDays(30)
            };
            Response.Cookies.Append("trusted_device", trustedToken, cookieOptions);
        }

        return Ok(new { token = tokenString });
    }

    private string GenerateJwtToken(User user)
    {
        var settings = _jwtSettings.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var token = new JwtSecurityToken(
            issuer:             settings.Issuer,
            audience:           settings.Audience,
            claims:             claims,
            expires:            DateTime.UtcNow.AddMinutes(settings.ExpiryMinutes),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private string GenerateTrustedDeviceToken(User user)
    {
        var settings = _jwtSettings.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim("purpose", "trusted_device")
        };

        var token = new JwtSecurityToken(
            issuer:             settings.Issuer,
            audience:           settings.Audience,
            claims:             claims,
            expires:            DateTime.UtcNow.AddDays(30),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private bool IsDeviceTrusted(User user)
    {
        if (!Request.Cookies.TryGetValue("trusted_device", out string? token))
        {
            _logger.LogInformation("No trusted_device cookie found for user {Email}", user.Email);
            return false;
        }

        var settings = _jwtSettings.Value;
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(settings.Key);

        try
        {
            tokenHandler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey         = new SymmetricSecurityKey(key),
                ValidateIssuer           = true,
                ValidIssuer              = settings.Issuer,
                ValidateAudience         = true,
                ValidAudience            = settings.Audience,
                ClockSkew                = TimeSpan.Zero
            }, out SecurityToken validatedToken);

            var jwtToken = (JwtSecurityToken)validatedToken;
            var userId = jwtToken.Claims.First(x => x.Type == JwtRegisteredClaimNames.Sub).Value;
            var purpose = jwtToken.Claims.FirstOrDefault(x => x.Type == "purpose")?.Value;

            bool matches = userId == user.Id.ToString() && purpose == "trusted_device";
            if (matches)
            {
                _logger.LogInformation("Trusted device token validated successfully for user {Email}", user.Email);
            }
            else
            {
                _logger.LogWarning("Trusted device token found but userId mismatch or wrong purpose for user {Email}. UserId: {UserId}, Purpose: {Purpose}", user.Email, userId, purpose);
            }
            return matches;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Trusted device token validation failed for user {Email}: {Message}", user.Email, ex.Message);
            return false;
        }
    }

    // POST /auth/forgot-password
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var email = request.Email.ToLowerInvariant();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user != null)
        {
            // Generate a cryptographically secure URL-safe Base64 token.
            var tokenBytes = new byte[32];
            RandomNumberGenerator.Fill(tokenBytes);
            string token = Convert.ToBase64String(tokenBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .Replace("=", "");

            // Compute SHA-256 hash of the plain-text token for storage at rest.
            string tokenHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(token)))
                .ToLowerInvariant();

            // Delete any existing reset tokens for this user.
            var existingTokens = _db.PasswordResetTokens.Where(p => p.UserId == user.Id);
            _db.PasswordResetTokens.RemoveRange(existingTokens);

            _db.PasswordResetTokens.Add(new PasswordResetToken
            {
                UserId    = user.Id,
                Token     = tokenHash,
                ExpiresAt = DateTime.UtcNow.AddHours(1)
            });

            await _db.SaveChangesAsync();

            // Send the plain-text token by email. Swallow exception to avoid revealing
            // whether the email exists, but log at Warning for operational visibility.
            try
            {
                await _emailService.SendPasswordResetTokenAsync(user.Email, token);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send password reset email to {Email}", user.Email);
            }
        }

        // Always return 200 — do not reveal whether the email is registered.
        return Ok(new { message = "If that email is registered, a reset link has been sent." });
    }

    // POST /auth/reset-password
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        // Step 1: Compute hash of the provided reset token.
        string tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(request.Token)))
            .ToLowerInvariant();

        // Step 2: Find matching valid token.
        var record = await _db.PasswordResetTokens
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Token == tokenHash && p.ExpiresAt > DateTime.UtcNow);

        if (record == null)
        {
            return BadRequest(new { error = "Invalid or expired reset token." });
        }

        // Step 3: Update user password and clear token.
        record.User.PasswordHash = _hasher.Hash(request.NewPassword);
        _db.PasswordResetTokens.Remove(record);

        await _db.SaveChangesAsync();

        return Ok(new { message = "Password reset successfully. You can now log in." });
    }

    // POST /auth/logout
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        // Optional: Perform server-side session cleanup if needed.
        // For stateless JWT, logging out typically involves the client discarding the token.
        // If Refresh Tokens were stored in a DB/Redis, they would be invalidated here.
        
        // GH-22: Clear the trusted_device cookie on logout if you want logout to reset 2FA
        Response.Cookies.Delete("trusted_device");

        return Ok(new { message = "Logged out successfully." });
    }

    // GET /auth/me
    [HttpGet("me")]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> Me()
    {
        // The [Authorize] attribute ensures this only runs for valid JWT tokens.
        // The token claims are available via the User property.
        var userIdString = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (!int.TryParse(userIdString, out int userId))
        {
            return Unauthorized();
        }

        var user = await _db.Users.FindAsync(userId);
        if (user == null)
        {
            return Unauthorized();
        }

        return Ok(new {
            id    = user.Id,
            email = user.Email,
            role  = user.Role
        });
    }
}
