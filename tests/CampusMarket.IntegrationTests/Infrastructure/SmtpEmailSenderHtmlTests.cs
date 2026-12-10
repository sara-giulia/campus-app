using System.Text;
using CampusMarket.Api.Infrastructure.Mailing;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace CampusMarket.IntegrationTests.Infrastructure;

// SmtpEmailSender.SendHtmlAsync against FakeSmtpServer. In the SmtpEnvironment collection, because it clears
// Email__Username for the test (no authentication) and puts it back afterwards.
[Collection(SmtpEnvironmentCollection.Name)]
public sealed class SmtpEmailSenderHtmlTests : IDisposable
{
    private const string UsernameVariable = "Email__Username";
    private const string From = "noreply@campusmarket.local";
    private const string To = "ana@student.ro";
    private const string Subject = "Weekly digest";
    private const string TextBody = "Hello Ana, Manual POO: 50 lei -> 40 lei";
    private const string HtmlBody = "<p>Hello Ana, <s>50 lei</s> <strong>40 lei</strong></p>";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly string? _savedUsername;

    public SmtpEmailSenderHtmlTests()
    {
        _savedUsername = Environment.GetEnvironmentVariable(UsernameVariable);
        Environment.SetEnvironmentVariable(UsernameVariable, null);
    }

    public void Dispose() => Environment.SetEnvironmentVariable(UsernameVariable, _savedUsername);

    [Fact]
    public async Task Given_TextAndHtml_When_SendingHtml_Then_DeliversAMultipartAlternativeWithBothParts()
    {
        // Arrange
        await using var server = new FakeSmtpServer();
        var sender = new SmtpEmailSender(Options.Create(
            new EmailOptions { Host = "127.0.0.1", Port = server.Port, From = From, UseSsl = false }));

        // Act
        await sender.SendHtmlAsync(To, Subject, TextBody, HtmlBody, CancellationToken.None).WaitAsync(Timeout);

        // Assert
        await server.Completion.WaitAsync(Timeout);
        server.MailFrom.Should().Contain(From);
        server.RcptTo.Should().ContainSingle().Which.Should().Contain(To);
        server.Data.Should().Contain($"Subject: {Subject}")
            .And.Contain("Content-Type: multipart/alternative");
        TextPart(server.Data!).Should().Be(TextBody);
        HtmlPart(server.Data!).Should().Be(HtmlBody);
    }

    // The text/plain part: its lines between the headers and the next boundary.
    private static string TextPart(string data) => string.Join("\n", PartLines(data, "Content-Type: text/plain"));

    // The text/html part comes base64-encoded (UTF-8), split in lines.
    private static string HtmlPart(string data) =>
        Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(PartLines(data, "Content-Type: text/html"))));

    // The fake server keeps the lines with the machine's line ending, so the split works with \r\n and \n.
    private static List<string> PartLines(string data, string contentType)
    {
        var lines = data.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var headers = lines.FindIndex(line => line.StartsWith(contentType, StringComparison.Ordinal));
        var bodyStart = lines.FindIndex(headers, line => line.Length == 0) + 1;
        var bodyEnd = lines.FindIndex(bodyStart, line => line.StartsWith("--", StringComparison.Ordinal));
        return lines.GetRange(bodyStart, bodyEnd - bodyStart);
    }
}
