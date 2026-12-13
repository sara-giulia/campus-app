using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Push;
using CampusMarket.Api.Infrastructure.Push;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Push;

public class WebPushSenderTests
{
    private static readonly PushPayload Payload = new("Title", "Body", "/url");

    private readonly FakeHttpMessageHandler _http = new() { Status = HttpStatusCode.Created };
    private readonly FakeLogger<WebPushSender> _logger = new();

    // Throwaway keys made for each run: no key is ever written in a file.
    private static (string Public, string Private) NewKeyPair()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(true);
        byte[] publicKey = [4, .. parameters.Q.X!, .. parameters.Q.Y!];
        return (Base64Url.EncodeToString(publicKey), Base64Url.EncodeToString(parameters.D));
    }

    private static PushOptions Configured()
    {
        var (publicKey, privateKey) = NewKeyPair();
        return new PushOptions { VapidPublicKey = publicKey, VapidPrivateKey = privateKey, VapidSubject = "mailto:test@example.com" };
    }

    private static PushSubscription Browser() => PushSubscription.Create(
        Guid.NewGuid(), "https://push.example.com/send/abc", NewKeyPair().Public,
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16)), PushContext.Now).Value;

    private WebPushSender Sender(PushOptions options) => new(new HttpClient(_http), Options.Create(options), _logger);

    private Task<PushSendResult> SendAsync(PushOptions options) =>
        Sender(options).SendAsync(Browser(), Payload, CancellationToken.None);

    [Fact]
    public async Task Given_ConfiguredKeys_When_Sending_Then_PostsToTheEndpoint()
    {
        var options = Configured();

        var result = await SendAsync(options);

        result.Should().Be(PushSendResult.Sent);
        Sender(options).PublicKey.Should().Be(options.VapidPublicKey);
        var request = _http.Requests.Should().ContainSingle().Subject.Request;
        request.RequestUri!.ToString().Should().Be("https://push.example.com/send/abc");
        request.Headers.Authorization.Should().NotBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, PushSendResult.Gone)]
    [InlineData(HttpStatusCode.Gone, PushSendResult.Gone)]
    [InlineData(HttpStatusCode.InternalServerError, PushSendResult.Failed)]
    public async Task Given_RefusingPushService_When_Sending_Then_ReturnsTheMatchingResult(
        HttpStatusCode status, PushSendResult expected)
    {
        _http.Status = status;

        (await SendAsync(Configured())).Should().Be(expected);
    }

    [Fact]
    public async Task Given_UnreachablePushService_When_Sending_Then_FailsWithoutLoggingTheEndpoint()
    {
        _http.Throw = new HttpRequestException("down");

        (await SendAsync(Configured())).Should().Be(PushSendResult.Failed);

        _logger.Entries.Should().ContainSingle().Which.Message.Should().NotContain("push.example.com");
    }

    // The request was aborted or the app is stopping: not a failed push, the cancellation propagates.
    [Fact]
    public async Task Given_CancelledToken_When_Sending_Then_ThrowsOperationCanceledWithoutLogging()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        // A real handler throws when the request is aborted; the fake throws what the test says.
        _http.Throw = new OperationCanceledException(cancellation.Token);

        var act = () => Sender(Configured()).SendAsync(Browser(), Payload, cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _logger.Entries.Should().BeEmpty();
    }

    // A TaskCanceledException while ct is still live is an HTTP timeout: a failed push, logged by type only.
    [Fact]
    public async Task Given_LiveTokenAndTimeout_When_Sending_Then_FailsAndLogsTheExceptionType()
    {
        _http.Throw = new TaskCanceledException("timeout");

        (await SendAsync(Configured())).Should().Be(PushSendResult.Failed);

        _logger.Entries.Should().Equal(new FakeLogger<WebPushSender>.LogEntry(
            Microsoft.Extensions.Logging.LogLevel.Warning, "A push notification was not sent (TaskCanceledException)"));
    }

    [Fact]
    public async Task Given_NoKeys_When_Sending_Then_FailsWithoutCallingAnyone()
    {
        var options = new PushOptions();

        (await SendAsync(options)).Should().Be(PushSendResult.Failed);

        Sender(options).PublicKey.Should().BeNull();
        _http.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_MalformedKeys_When_Sending_Then_FailsWithoutThrowing()
    {
        var options = new PushOptions { VapidPublicKey = "bad", VapidPrivateKey = "bad", VapidSubject = "mailto:a@example.com" };

        (await SendAsync(options)).Should().Be(PushSendResult.Failed);
    }
}
