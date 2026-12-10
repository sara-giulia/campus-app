namespace CampusMarket.Api.Common.Email;

// Sends a transactional email. The implementation lives in Infrastructure/Mailing.
// Three implementations are registered: BrevoEmailSender when Email__ApiKey is set,
// SmtpEmailSender when Email:Host is set, LoggingEmailSender otherwise, so the API
// runs without SMTP (Render free blocks outbound SMTP ports, so Brevo's HTTP API
// is used there).
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);

    // An email with an HTML part next to the plain-text one; a mail client that does not show HTML
    // shows the text. A sender without HTML support sends only the text.
    Task SendHtmlAsync(string to, string subject, string textBody, string htmlBody, CancellationToken ct = default) =>
        SendAsync(to, subject, textBody, ct);
}
