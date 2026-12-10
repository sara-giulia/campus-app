using System.Collections.Concurrent;
using CampusMarket.Api.Common.Email;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Replaces the email service in a test host: remembers every email, and can fail like an unreachable SMTP server.
public sealed class RecordingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<SentEmail> _sent = new();
    private int _attempts;

    public bool Throws { get; init; }

    public IReadOnlyCollection<SentEmail> Sent => _sent.ToArray();

    public int Attempts => Volatile.Read(ref _attempts);

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        Interlocked.Increment(ref _attempts);
        if (Throws)
            throw new InvalidOperationException("secret: the SMTP server is down");

        _sent.Enqueue(new SentEmail(to, subject, body));
        return Task.CompletedTask;
    }

    // Same as SendAsync, and keeps the HTML part too (the weekly digest).
    public Task SendHtmlAsync(string to, string subject, string textBody, string htmlBody, CancellationToken ct = default)
    {
        Interlocked.Increment(ref _attempts);
        if (Throws)
            throw new InvalidOperationException("secret: the SMTP server is down");

        _sent.Enqueue(new SentEmail(to, subject, textBody, htmlBody));
        return Task.CompletedTask;
    }

    // HtmlBody is null for a text-only email (SendAsync).
    public sealed record SentEmail(string To, string Subject, string Body, string? HtmlBody = null);
}
