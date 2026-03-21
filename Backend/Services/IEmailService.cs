namespace Backend.Services;

public interface IEmailService
{
    Task SendTwoFactorCodeAsync(string toEmail, string code);
    Task SendPasswordResetTokenAsync(string toEmail, string token);
}
