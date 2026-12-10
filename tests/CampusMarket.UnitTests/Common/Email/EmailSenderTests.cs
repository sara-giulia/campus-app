using CampusMarket.Api.Common.Email;

namespace CampusMarket.UnitTests.Common.Email;

// The default SendHtmlAsync of IEmailSender, for a sender that only implements SendAsync.
public class EmailSenderTests
{
    [Fact]
    public async Task Given_SenderWithoutHtmlSupport_When_SendingHtml_Then_SendsOnlyTheText()
    {
        var textOnly = new TextOnlySender();
        IEmailSender sender = textOnly;

        await sender.SendHtmlAsync("ana@student.ro", "Digest", "plain text", "<p>html</p>", CancellationToken.None);

        textOnly.Sent.Should().Equal(("ana@student.ro", "Digest", "plain text"));
    }

    private sealed class TextOnlySender : IEmailSender
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = [];

        public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
        {
            Sent.Add((to, subject, body));
            return Task.CompletedTask;
        }
    }
}
