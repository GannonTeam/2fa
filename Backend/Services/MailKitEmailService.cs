using Backend.Settings;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Backend.Services;

public class MailKitEmailService : IEmailService
{
    private readonly EmailSettings _settings;

    public MailKitEmailService(IOptions<EmailSettings> options)
    {
        _settings = options.Value;
    }

    public async Task SendTwoFactorCodeAsync(string toEmail, string code)
    {
        var message = BuildMessage(
            toEmail,
            subject: "Your 2FA Code",
            body: $"Your 2FA code is: {code}. It expires in 5 minutes.");

        await SendAsync(message);
    }

    public async Task SendPasswordResetTokenAsync(string toEmail, string token)
    {
        var message = BuildMessage(
            toEmail,
            subject: "Password Reset Request",
            body: $"Your password reset token is: {token}. It expires in 1 hour.");

        await SendAsync(message);
    }

    private MimeMessage BuildMessage(string toEmail, string subject, string body)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.SenderName, _settings.SenderAddress));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };
        return message;
    }

    private async Task SendAsync(MimeMessage message)
    {
        // Exceptions propagate to the caller; the controller handles them.
        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(_settings.SmtpHost, _settings.SmtpPort, SecureSocketOptions.StartTls);

        if (!string.IsNullOrEmpty(_settings.SmtpUsername))
        {
            await smtp.AuthenticateAsync(_settings.SmtpUsername, _settings.SmtpPassword);
        }

        await smtp.SendAsync(message);
        await smtp.DisconnectAsync(true);
    }
}
