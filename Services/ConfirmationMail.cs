using System.Net.Sockets;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using MimeKit;

namespace UserListApp.Services;

public class ConfirmationMail(IDataProtectionProvider protection, IConfiguration config, ILogger<ConfirmationMail> logger)
{
    private readonly ITimeLimitedDataProtector tokens = protection.CreateProtector("UserListApp.Confirm.v1").ToTimeLimitedDataProtector();

    public long ReadToken(string token) => long.Parse(tokens.Unprotect(token));

    public async Task<bool> Send(long id, string email)
    {
        var origin = config["APP_URL"]?.Trim().TrimEnd('/');
        var sender = config["GMAIL_ADDRESS"]?.Trim();
        var password = config["GMAIL_APP_PASSWORD"]?.Replace(" ", "").Trim();

        if (string.IsNullOrEmpty(origin) || string.IsNullOrEmpty(sender) || string.IsNullOrEmpty(password))
        {
            logger.LogWarning("Confirmation email skipped. Set APP_URL, GMAIL_ADDRESS and GMAIL_APP_PASSWORD.");

            return false;
        }

        if (!MailboxAddress.TryParse(sender, out var from) || !MailboxAddress.TryParse(email, out var recipient))
        {
            logger.LogWarning("Invalid sender or recipient for confirmation email for user {UserId}.", id);

            return false;
        }

        var token = tokens.Protect(id.ToString(), TimeSpan.FromDays(1));
        var link = $"{origin}/register/confirm?token={Uri.EscapeDataString(token)}";
        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress("User List App", from.Address));
        message.To.Add(recipient);
        message.Subject = "Confirm your User List App email";
        message.Body = new TextPart("plain")
        {
            Text = $"Welcome to User List App! Confirm your email within 24 hours by following this link: {link}"
        };

        using var smtp = new SmtpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var accepted = false;
        logger.LogInformation("Sending confirmation email for user {UserId} via Gmail.", id);

        try
        {
            await smtp.ConnectAsync("smtp.gmail.com", 465, SecureSocketOptions.SslOnConnect, timeout.Token);
            await smtp.AuthenticateAsync(from.Address, password, timeout.Token);
            await smtp.SendAsync(new SmtpSendRequest(message), timeout.Token);
            accepted = true;
            logger.LogInformation("Gmail accepted the confirmation email for user {UserId}.", id);
            await smtp.DisconnectAsync(true, timeout.Token);
        }
        catch (AuthenticationException)
        {
            logger.LogWarning("Gmail sign-in failed. Check GMAIL_ADDRESS and the Google app password in GMAIL_APP_PASSWORD.");
        }
        catch (SmtpCommandException error)
        {
            logger.LogWarning("Gmail rejected the confirmation email for user {UserId}. SMTP status {StatusCode}, {Reason}.",
                id, (int)error.StatusCode, error.ErrorCode);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Gmail SMTP timed out after 15 seconds.");
        }
        catch (Exception error) when (error is IOException or SocketException or SmtpProtocolException or SslHandshakeException)
        {
            logger.LogWarning("Gmail SMTP connection failed. Network error: {Reason}.", error.GetBaseException().GetType().Name);
        }

        return accepted;
    }
}
