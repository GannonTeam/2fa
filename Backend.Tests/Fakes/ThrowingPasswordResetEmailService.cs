using Backend.Services;

namespace Backend.Tests.Fakes;

/// <summary>
/// IEmailService stub used to simulate SMTP failures on SendPasswordResetTokenAsync.
/// SendTwoFactorCodeAsync is a no-op.
/// Used by ForgotPassword_SmtpThrows_Returns200NoException.
/// </summary>
public class ThrowingPasswordResetEmailService : IEmailService
{
    public Task SendTwoFactorCodeAsync(string toEmail, string code)
        => Task.CompletedTask;

    public Task SendPasswordResetTokenAsync(string toEmail, string token)
        => throw new InvalidOperationException("Simulated SMTP failure.");
}
