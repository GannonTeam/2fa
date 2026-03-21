using Backend.Services;

namespace Backend.Tests.Fakes;

public class CapturingEmailService : IEmailService
{
    public string? LastPasswordResetToken { get; private set; }

    public Task SendTwoFactorCodeAsync(string toEmail, string code)
        => Task.CompletedTask;

    public Task SendPasswordResetTokenAsync(string toEmail, string token)
    {
        LastPasswordResetToken = token;
        return Task.CompletedTask;
    }
}
