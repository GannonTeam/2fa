using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Tests.Helpers;

/// <summary>
/// Generates signed JWT strings for use in integration tests.
/// Uses the same algorithm (HmacSha256) and claim layout as AuthController.VerifyTwoFactor.
/// </summary>
public static class JwtTestHelper
{
    /// <summary>
    /// The 32-character test key shared by all test classes.
    /// Must not be used in production.
    /// </summary>
    public const string TestKey = "TestKey_ForUnitTests_NotForProd!!";

    /// <summary>
    /// Builds and returns a signed JWT string for a test user.
    /// </summary>
    public static string GenerateTestToken(
        string email,
        string role,
        int userId,
        string key,
        string issuer,
        string audience)
    {
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var creds = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role)
        };

        var token = new JwtSecurityToken(
            issuer:             issuer,
            audience:           audience,
            claims:             claims,
            expires:            DateTime.UtcNow.AddMinutes(60),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
