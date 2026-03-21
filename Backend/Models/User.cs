namespace Backend.Models;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool Is2faEnabled { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Role { get; set; } = "regular";
    public bool IsPasskeyEnabled { get; set; } = false;

    public ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = new List<PasswordResetToken>();
    public ICollection<TwoFactorCode> TwoFactorCodes { get; set; } = new List<TwoFactorCode>();
    public ICollection<PasskeyCredential> PasskeyCredentials { get; set; } = [];
}
