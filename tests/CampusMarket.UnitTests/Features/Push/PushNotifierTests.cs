using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Features.Push;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Logging;

namespace CampusMarket.UnitTests.Features.Push;

public class PushNotifierTests
{
    private static readonly Guid MemberId = Guid.NewGuid();
    private static readonly PushPayload Payload = new("Title", "Body", "/url");
    private readonly PushContext _push = new();

    private Task<PushDelivery> SendAsync() => _push.Notifier.SendAsync(MemberId, Payload, CancellationToken.None);

    [Fact]
    public async Task Given_OwnAndForeignSubscriptions_When_Sending_Then_SendsOnlyToTheMember()
    {
        var own = _push.Subscribe(MemberId);
        _push.Subscribe(Guid.NewGuid(), "other");

        var delivery = await SendAsync();

        delivery.Should().Be(new PushDelivery(1, 0));
        _push.Sender.Sent.Should().Equal((MemberId, own.Endpoint, Payload));
        _push.UnitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoSubscriptions_When_Sending_Then_SendsNothing()
    {
        var delivery = await SendAsync();

        delivery.Should().Be(new PushDelivery(0, 0));
        _push.Sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_PushNotConfigured_When_Sending_Then_SendsNothing()
    {
        _push.Sender.PublicKey = null;
        _push.Subscribe(MemberId);

        var delivery = await SendAsync();

        delivery.Should().Be(new PushDelivery(0, 0));
        _push.Sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_GoneAndFailedSubscriptions_When_Sending_Then_DeletesOnlyTheGoneOne()
    {
        var working = _push.Subscribe(MemberId, "working");
        var gone = _push.Subscribe(MemberId, "gone");
        var failing = _push.Subscribe(MemberId, "failing");
        _push.Sender.ResultByEndpoint[gone.Endpoint] = PushSendResult.Gone;
        _push.Sender.ResultByEndpoint[failing.Endpoint] = PushSendResult.Failed;

        var delivery = await SendAsync();

        delivery.Should().Be(new PushDelivery(1, 1));
        _push.Subscriptions.Items.Should().BeEquivalentTo([working, failing]);
        _push.UnitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_MoreSubscriptionsThanTheLimit_When_Sending_Then_SendsToTheNewestOnes()
    {
        for (var i = 0; i <= PushNotifier.MaxSubscriptions; i++)
            _push.Subscribe(MemberId, $"b{i}", PushContext.Now.AddMinutes(i));

        var delivery = await SendAsync();

        delivery.Sent.Should().Be(PushNotifier.MaxSubscriptions);
        _push.Sender.Sent.Should().NotContain(s => s.Endpoint.EndsWith("/b0"));
    }

    [Fact]
    public async Task Given_ThrowingSender_When_Sending_Then_LogsAndDoesNotThrow()
    {
        _push.Subscribe(MemberId);
        _push.Sender.Throw = new InvalidOperationException("boom");

        var delivery = await SendAsync();

        delivery.Should().Be(new PushDelivery(0, 0));
        _push.Logger.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Warning);
    }

    // The request was aborted or the app is stopping: not a failed push, the caller must end too.
    [Fact]
    public async Task Given_CancelledToken_When_SenderThrowsOperationCanceled_Then_ItPropagatesWithoutLogging()
    {
        _push.Subscribe(MemberId);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        _push.Sender.Throw = new OperationCanceledException(cancellation.Token);

        var act = () => _push.Notifier.SendAsync(MemberId, Payload, cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _push.Logger.Entries.Should().BeEmpty();
    }

    // A TaskCanceledException while ct is still live is an HTTP timeout: a failed push like any other.
    [Fact]
    public async Task Given_LiveToken_When_SenderThrowsTaskCanceled_Then_LogsAWarningAndReturnsNothingSent()
    {
        _push.Subscribe(MemberId);
        _push.Sender.Throw = new TaskCanceledException("timeout");

        var delivery = await SendAsync();

        delivery.Should().Be(new PushDelivery(0, 0));
        _push.Logger.Entries.Should().Equal(new FakeLogger<PushNotifier>.LogEntry(
            LogLevel.Warning, $"Push notifications for member {MemberId} failed"));
    }

    // Any other exception is a failed push even when ct is cancelled.
    [Fact]
    public async Task Given_CancelledToken_When_SenderThrowsAnotherException_Then_LogsAWarningAndDoesNotThrow()
    {
        _push.Subscribe(MemberId);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        _push.Sender.Throw = new InvalidOperationException("boom");

        var delivery = await _push.Notifier.SendAsync(MemberId, Payload, cancellation.Token);

        delivery.Should().Be(new PushDelivery(0, 0));
        _push.Logger.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Warning);
    }

    [Fact]
    public async Task Given_FailingCommit_When_RemovingGoneSubscription_Then_DoesNotThrow()
    {
        _push.Subscribe(MemberId);
        _push.Sender.Result = PushSendResult.Gone;
        _push.UnitOfWork.CommitException = new InvalidOperationException("database");

        var delivery = await SendAsync();

        delivery.Should().Be(new PushDelivery(0, 0));
    }
}
