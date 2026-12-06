using System.Net;
using System.Net.Mail;

namespace Ins4ImageStudio.Services;

public interface IAccountEmailSender
{
    bool IsConfigured { get; }
    Task<bool> SendPasswordResetAsync(string email, string resetUrl, CancellationToken ct);
}

public sealed class SmtpAccountEmailSender(IConfiguration configuration, ILogger<SmtpAccountEmailSender> logger) : IAccountEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["Smtp:Host"])
        && !string.IsNullOrWhiteSpace(configuration["Smtp:From"]);

    public async Task<bool> SendPasswordResetAsync(string email, string resetUrl, CancellationToken ct)
    {
        if (!IsConfigured) return false;
        try
        {
            using var message = new MailMessage(configuration["Smtp:From"]!, email)
            {
                Subject = "Reset your Ins4ImageStudio password",
                Body = $"Use this one-time link to reset your password. If you did not request it, ignore this email.\n\n{resetUrl}",
                IsBodyHtml = false
            };
            using var client = new SmtpClient(configuration["Smtp:Host"]!,
                int.TryParse(configuration["Smtp:Port"], out var port) ? port : 587)
            {
                EnableSsl = !bool.TryParse(configuration["Smtp:EnableSsl"], out var ssl) || ssl,
                Timeout = 15000
            };
            var username = configuration["Smtp:Username"];
            var password = configuration["Smtp:Password"];
            if (!string.IsNullOrWhiteSpace(username))
                client.Credentials = new NetworkCredential(username, password);
            await client.SendMailAsync(message, ct);
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or OperationCanceledException)
        {
            logger.LogWarning("Password reset email could not be sent; error type {ErrorType}.", ex.GetType().Name);
            return false;
        }
    }
}
