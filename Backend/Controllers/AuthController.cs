// IMPORTANT: Never log request.Password or request.NewPassword at any log level.
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Backend.Data;
using Backend.DTOs;
using Backend.Models;
using Backend.Services;
using Backend.Settings;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Controllers;

[ApiController]
[Route("[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly IEmailService _emailService;
    private readonly IRateLimitService _rateLimitService;
    private readonly IVerifyRateLimitService _verifyRateLimitService;
    private readonly ITwoFactorCodeService _twoFactorCodeService;
    private readonly ILogger<AuthController> _logger;
    private readonly IOptions<JwtSettings> _jwtSettings;
    private readonly IFido2 _fido2;
    private readonly IPasskeyChallengeStore _challengeStore;

    public AuthController(
        AppDbContext db,
        IPasswordHasher hasher,
        IEmailService emailService,
        IRateLimitService rateLimitService,
        IVerifyRateLimitService verifyRateLimitService,
        ITwoFactorCodeService twoFactorCodeService,
        ILogger<AuthController> logger,
        IOptions<JwtSettings> jwtSettings,
        IFido2 fido2,
        IPasskeyChallengeStore challengeStore)
    {
        _db = db;
        _hasher = hasher;
        _emailService = emailService;
        _rateLimitService = rateLimitService;
        _verifyRateLimitService = verifyRateLimitService;
        _twoFactorCodeService = twoFactorCodeService;
        _logger = logger;
        _jwtSettings = jwtSettings;
        _fido2 = fido2;
        _challengeStore = challengeStore;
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

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        await _verifyRateLimitService.ResetAsync(user.Id);
        return Ok(new { token = tokenString });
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
        // Hash the incoming token using the same algorithm used at storage time.
        string incomingHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(request.Token)))
            .ToLowerInvariant();

        var tokenRecord = await _db.PasswordResetTokens
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Token == incomingHash && p.ExpiresAt > DateTime.UtcNow);

        if (tokenRecord == null)
        {
            return BadRequest(new { error = "Invalid or expired reset token." });
        }

        tokenRecord.User.PasswordHash = _hasher.Hash(request.NewPassword);

        _db.PasswordResetTokens.Remove(tokenRecord);
        await _db.SaveChangesAsync();

        return Ok(new { message = "Password reset successfully." });
    }

    // PUT /auth/account
    [Authorize]
    [HttpPut("account")]
    public async Task<IActionResult> UpdateAccount([FromBody] UpdateAccountRequest request)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var user = await _db.Users.SingleOrDefaultAsync(u => u.Id == userId);

        bool credentialsValid;
        try
        {
            credentialsValid = user != null && _hasher.Verify(request.CurrentPassword, user.PasswordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return Unauthorized(new { error = "Invalid credentials." });
        }

        if (!credentialsValid)
            return Unauthorized(new { error = "Invalid credentials." });

        // At least one of newEmail or newPassword must be provided.
        bool hasNewEmail = !string.IsNullOrWhiteSpace(request.NewEmail);
        bool hasNewPassword = !string.IsNullOrWhiteSpace(request.NewPassword);

        if (!hasNewEmail && !hasNewPassword)
            return BadRequest(new { error = "At least one of newEmail or newPassword must be provided." });

        if (hasNewEmail && request.NewEmail != user!.Email)
        {
            var newEmailNormalised = request.NewEmail!.ToLowerInvariant();
            bool taken = await _db.Users.AnyAsync(u => u.Email == newEmailNormalised);
            if (taken)
                return Conflict(new { error = "Email already in use." });

            user.Email = newEmailNormalised;
        }

        if (hasNewPassword)
        {
            user!.PasswordHash = _hasher.Hash(request.NewPassword!);
        }

        await _db.SaveChangesAsync();
        return Ok(new { message = "Account updated." });
    }

    // DELETE /auth/account
    [Authorize]
    [HttpDelete("account")]
    public async Task<IActionResult> DeleteAccount([FromBody] DeleteAccountRequest request)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var user = await _db.Users.SingleOrDefaultAsync(u => u.Id == userId);

        bool credentialsValid;
        try
        {
            credentialsValid = user != null && _hasher.Verify(request.CurrentPassword, user.PasswordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return Unauthorized(new { error = "Invalid credentials." });
        }

        if (!credentialsValid)
            return Unauthorized(new { error = "Invalid credentials." });

        _db.Users.Remove(user!);
        await _db.SaveChangesAsync();

        _logger.LogWarning("Account deleted for user id {UserId}", userId);

        return Ok(new { message = "Account deleted." });
    }

    // ── Passkey / WebAuthn Endpoints ──────────────────────────────────────────

    // POST /auth/passkey/register-options
    [HttpPost("passkey/register-options")]
    public async Task<IActionResult> PasskeyRegisterOptions([FromBody] PasskeyRegisterOptionsRequest request)
    {
        var email = request.Email.ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.PasskeyCredentials)
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user == null)
            return NotFound(new { error = "User not found." });

        var fido2User = new Fido2User
        {
            Id          = Encoding.UTF8.GetBytes(user.Id.ToString()),
            Name        = user.Email,
            DisplayName = user.Email
        };

        var existingCredentials = user.PasskeyCredentials
            .Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))
            .ToList();

        var authenticatorSelection = new AuthenticatorSelection
        {
            UserVerification = UserVerificationRequirement.Required,
            RequireResidentKey = true
        };

        var options = _fido2.RequestNewCredential(
            fido2User,
            existingCredentials,
            authenticatorSelection,
            AttestationConveyancePreference.None,
            null!);

        var nonceBytes = new byte[32];
        RandomNumberGenerator.Fill(nonceBytes);
        string nonce = Base64Url.Encode(nonceBytes);

        _challengeStore.StoreChallenge(nonce, options.Challenge, TimeSpan.FromMinutes(5));

        return Ok(new { nonce, options });
    }

    // POST /auth/passkey/register-complete
    [HttpPost("passkey/register-complete")]
    public async Task<IActionResult> PasskeyRegisterComplete([FromBody] PasskeyRegisterCompleteRequest request)
    {
        if (!_challengeStore.TryConsumeChallenge(request.Nonce, out var challenge))
            return BadRequest(new { error = "Invalid or expired challenge." });

        // Reconstruct the original options with the stored challenge so Fido2NetLib
        // can validate the clientDataJSON hash.
        var options = new CredentialCreateOptions { Challenge = challenge };

        Fido2.CredentialMakeResult result;
        try
        {
            result = await _fido2.MakeNewCredentialAsync(
                request.Attestation,
                options,
                async (credParams, ct) =>
                {
                    var exists = await _db.PasskeyCredentials
                        .AnyAsync(c => c.CredentialId == credParams.CredentialId, ct);
                    return !exists;
                },
                null,
                CancellationToken.None);
        }
        catch (Fido2VerificationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }

        var userId = int.Parse(Encoding.UTF8.GetString(result.Result.User.Id));
        var user = await _db.Users.FindAsync(userId);
        if (user == null)
            return BadRequest(new { error = "User not found." });

        var credential = new PasskeyCredential
        {
            UserId       = userId,
            CredentialId = result.Result.CredentialId,
            PublicKey    = result.Result.PublicKey,
            SignCount    = result.Result.Counter,
            AaguidHex    = result.Result.Aaguid == Guid.Empty ? null : result.Result.Aaguid.ToString("N"),
            CreatedAt    = DateTime.UtcNow,
            LastUsedAt   = null
        };

        _db.PasskeyCredentials.Add(credential);
        user.IsPasskeyEnabled = true;
        await _db.SaveChangesAsync();

        return Ok(new { message = "Passkey registered." });
    }

    // POST /auth/passkey/assert-options
    [HttpPost("passkey/assert-options")]
    public async Task<IActionResult> PasskeyAssertOptions([FromBody] PasskeyAssertOptionsRequest request)
    {
        var email = request.Email.ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.PasskeyCredentials)
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user == null)
            return NotFound(new { error = "User not found." });

        if (!user.IsPasskeyEnabled)
            return BadRequest(new { error = "Passkey authentication is not enabled for this account." });

        var allowedCredentials = user.PasskeyCredentials
            .Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))
            .ToList();

        var options = _fido2.GetAssertionOptions(
            allowedCredentials,
            UserVerificationRequirement.Required,
            null!);

        var nonceBytes = new byte[32];
        RandomNumberGenerator.Fill(nonceBytes);
        string nonce = Base64Url.Encode(nonceBytes);

        _challengeStore.StoreChallenge(nonce, options.Challenge, TimeSpan.FromMinutes(5));

        return Ok(new { nonce, options });
    }

    // POST /auth/passkey/assert-complete
    [HttpPost("passkey/assert-complete")]
    public async Task<IActionResult> PasskeyAssertComplete([FromBody] PasskeyAssertCompleteRequest request)
    {
        if (!_challengeStore.TryConsumeChallenge(request.Nonce, out var challenge))
            return BadRequest(new { error = "Invalid or expired challenge." });

        var credential = await _db.PasskeyCredentials
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.CredentialId == request.Assertion.Id);

        if (credential == null)
            return BadRequest(new { error = "Credential not found." });

        var options = new AssertionOptions { Challenge = challenge };

        AssertionVerificationResult assertionResult;
        try
        {
            assertionResult = await _fido2.MakeAssertionAsync(
                request.Assertion,
                options,
                credential.PublicKey,
                credential.SignCount,
                async (handleParams, ct) =>
                {
                    // Verify the user handle matches the expected userId encoded as UTF-8 bytes.
                    var expectedHandle = Encoding.UTF8.GetBytes(credential.UserId.ToString());
                    return handleParams.UserHandle != null &&
                           handleParams.UserHandle.SequenceEqual(expectedHandle);
                },
                null,
                CancellationToken.None);
        }
        catch (Fido2VerificationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }

        credential.SignCount  = assertionResult.Counter;
        credential.LastUsedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new { message = "Passkey authentication successful.", email = credential.User.Email });
    }
}
