using CampusMarket.Api.Common.Email;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeEmailSender : IEmailSender
{
    public List<SentEmail> Items { get; } = new();

    // When set, SendAsync and SendHtmlAsync throw it and record nothing.
    public Exception? ThrowOnSend { get; set; }

    // When set together with ThrowOnSend, only the emails to this address throw.
    public string? ThrowOnlyTo { get; set; }

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        ThrowIfSet(to);

        Items.Add(new SentEmail(to, subject, body));
        return Task.CompletedTask;
    }

    public Task SendHtmlAsync(string to, string subject, string textBody, string htmlBody, CancellationToken ct = default)
    {
        ThrowIfSet(to);

        Items.Add(new SentEmail(to, subject, textBody, htmlBody));
        return Task.CompletedTask;
    }

    private void ThrowIfSet(string to)
    {
        if (ThrowOnSend is not null && (ThrowOnlyTo is null || ThrowOnlyTo == to))
            throw ThrowOnSend;
    }

    // Html is null for an email sent with SendAsync.
    public sealed record SentEmail(string To, string Subject, string Body, string? Html = null);
}
