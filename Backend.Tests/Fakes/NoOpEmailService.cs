using Backend.Services;

namespace Backend.Tests.Fakes;

/// <summary>
/// IEmailService stub used in integration tests. Never sends real emails or throws.
/// Exposes ShouldThrowOnPasswordReset to simulate SMTP failures for the ForgotPassword tests.
/// </summary>
public class NoOpEmailService : IEmailService
{
    public bool ShouldThrowOnPasswordReset { get; set; } = false;

    public int TwoFactorCallCount { get; private set; }
    public int PasswordResetCallCount { get; private set; }

    public Task SendTwoFactorCodeAsync(string toEmail, string code)
    {
        TwoFactorCallCount++;
        return Task.CompletedTask;
    }

    public Task SendPasswordResetTokenAsync(string toEmail, string token)
    {
        PasswordResetCallCount++;
        if (ShouldThrowOnPasswordReset)
            throw new InvalidOperationException("Simulated SMTP failure.");
        return Task.CompletedTask;
    }
}
