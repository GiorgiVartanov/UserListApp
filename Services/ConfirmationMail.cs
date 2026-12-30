using System.Net.Http.Headers;
using Microsoft.AspNetCore.DataProtection;

namespace UserListApp.Services;

public class ConfirmationMail(HttpClient client, IDataProtectionProvider protection,
    IConfiguration config, ILogger<ConfirmationMail> logger)
{
    private readonly ITimeLimitedDataProtector tokens = protection.CreateProtector("UserListApp.Confirm.v1").ToTimeLimitedDataProtector();

    public long ReadToken(string token) => long.Parse(tokens.Unprotect(token));

    public async Task<bool> Send(long id, string email)
    {
        var origin = config["APP_URL"]?.TrimEnd('/');
        var key = config["RESEND_API_KEY"];
        var sender = config["EMAIL_FROM"];
        if (string.IsNullOrWhiteSpace(origin) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(sender))
        {
            logger.LogWarning("Configure APP_URL, EMAIL_FROM and RESEND_API_KEY for confirmation emails.");

            return false;
        }

        var token = tokens.Protect(id.ToString(), TimeSpan.FromDays(1));
        var link = $"{origin}/register/confirm?token={Uri.EscapeDataString(token)}";
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = JsonContent.Create(new
        {
            from = sender,
            to = new[] { email },
            subject = "Confirm your User List App email",
            text = $"Welcome to User List App! Confirm your email within 24 hours by following this link: {link}"
        });
        try
        {
            using var result = await client.SendAsync(request);
            if (!result.IsSuccessStatusCode)
                logger.LogWarning("Resend rejected the confirmation email with HTTP {Code}", (int)result.StatusCode);

            return result.IsSuccessStatusCode;
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(error, "Could not reach Resend.");

            return false;
        }
    }
}
