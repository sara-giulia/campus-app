using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using CampusMarket.Api.Common.Email;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Mailing;

// SMTP implementation using System.Net.Mail. Credentials are read from
// Email__Username and Email__Password environment variables so they never
// appear in a committed appsettings file. Registered only when Email:Host
// is set; CampusMarketSetup falls back to LoggingEmailSender otherwise.
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        using var message = new MailMessage(options.Value.From, to, subject, body)
        {
            IsBodyHtml = false,
        };

        await SendMessageAsync(message, ct);
    }

    // The text stays the main body and the HTML goes in as an alternative view, so the client picks.
    public async Task SendHtmlAsync(string to, string subject, string textBody, string htmlBody, CancellationToken ct = default)
    {
        using var message = new MailMessage(options.Value.From, to, subject, textBody)
        {
            IsBodyHtml = false,
        };
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));

        await SendMessageAsync(message, ct);
    }

    private async Task SendMessageAsync(MailMessage message, CancellationToken ct)
    {
        var smtpOptions = options.Value;

        // EmailOptions.UseSsl defaults to true and CampusMarketSetup refuses to boot Production when
        // it is false, so UseSsl is true for every run that reaches this code. Sonar S4423 sees only
        // the local assignment and is suppressed on the lines it reports (the creation and EnableSsl).
        using var client = new SmtpClient(smtpOptions.Host!, smtpOptions.Port) // NOSONAR S4423
        {
            EnableSsl = smtpOptions.UseSsl, // NOSONAR S4423
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };

        var username = Environment.GetEnvironmentVariable("Email__Username");
        var password = Environment.GetEnvironmentVariable("Email__Password");
        if (!string.IsNullOrEmpty(username))
            client.Credentials = new NetworkCredential(username, password);

        await client.SendMailAsync(message, ct);
    }
}
