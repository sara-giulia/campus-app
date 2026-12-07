using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.Push;
using CampusMarket.Api.Features.Push.GetPushPublicKey;
using CampusMarket.Api.Features.Push.SendTestPush;
using CampusMarket.Api.Features.Push.SubscribePush;
using CampusMarket.Api.Features.Push.UnsubscribePush;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Push;

public class PushHandlersTests
{
    private static readonly Guid MemberId = Guid.NewGuid();
    private readonly PushContext _push = new();

    private Task<Result<GetPushPublicKeyResponse>> GetKeyAsync() =>
        new GetPushPublicKeyHandler(_push.Sender).HandleAsync(new GetPushPublicKeyQuery(), CancellationToken.None);

    private Task<Result<Guid>> SubscribeAsync(string endpoint, string p256dh) =>
        new SubscribePushHandler(_push.Subscriptions, _push.UnitOfWork, new FixedTimeProvider(PushContext.Now))
            .HandleAsync(new SubscribePushCommand(MemberId, endpoint, p256dh, "auth"), CancellationToken.None);

    private async Task<bool> UnsubscribeAsync(string? endpoint) =>
        (await new UnsubscribePushHandler(_push.Subscriptions, _push.UnitOfWork)
            .HandleAsync(new UnsubscribePushCommand(MemberId, endpoint), CancellationToken.None)).Value;

    private Task<Result<PushDelivery>> SendTestAsync() =>
        new SendTestPushHandler(_push.Sender, _push.Notifier)
            .HandleAsync(new SendTestPushCommand(MemberId), CancellationToken.None);

    [Fact]
    public async Task Given_ConfiguredPush_When_GettingThePublicKey_Then_ReturnsIt()
    {
        (await GetKeyAsync()).Value.PublicKey.Should().Be("test-public-key");
    }

    [Fact]
    public async Task Given_NoKeys_When_GettingThePublicKey_Then_ReturnsNotConfigured()
    {
        _push.Sender.PublicKey = null;

        (await GetKeyAsync()).Error.Should().Be(PushErrors.NotConfigured());
    }

    [Fact]
    public async Task Given_NewEndpoint_When_Subscribing_Then_AddsIt()
    {
        var result = await SubscribeAsync("https://push.example.com/new", "key");

        var saved = _push.Subscriptions.Items.Should().ContainSingle().Subject;
        saved.Id.Should().Be(result.Value);
        saved.MemberId.Should().Be(MemberId);
        saved.CreatedAt.Should().Be(PushContext.Now);
        _push.UnitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_EndpointOfAnotherMember_When_Subscribing_Then_UpdatesTheSameRow()
    {
        var existing = _push.Subscribe(Guid.NewGuid());

        var result = await SubscribeAsync(existing.Endpoint, "new-key");

        result.Value.Should().Be(existing.Id);
        _push.Subscriptions.Items.Should().ContainSingle();
        existing.MemberId.Should().Be(MemberId);
        existing.P256dh.Should().Be("new-key");
        existing.Auth.Should().Be("auth");
    }

    [Fact]
    public async Task Given_InvalidEndpoint_When_Subscribing_Then_FailsAndSavesNothing()
    {
        var result = await SubscribeAsync("http://push.example.com/a", "key");

        result.Error.Code.Should().Be("Push.InvalidEndpoint");
        _push.Subscriptions.Items.Should().BeEmpty();
        _push.UnitOfWork.SaveCount.Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Given_ASubscription_When_Unsubscribing_Then_DeletesOnlyTheCallersOwn(bool own)
    {
        var existing = _push.Subscribe(own ? MemberId : Guid.NewGuid());

        (await UnsubscribeAsync(existing.Endpoint)).Should().Be(own);

        _push.Subscriptions.Items.Should().HaveCount(own ? 0 : 1);
        _push.UnitOfWork.SaveCount.Should().Be(own ? 1 : 0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://push.example.com/unknown")]
    public async Task Given_UnknownEndpoint_When_Unsubscribing_Then_DoesNothing(string? endpoint)
    {
        (await UnsubscribeAsync(endpoint)).Should().BeFalse();
        _push.UnitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ASubscription_When_SendingATest_Then_SendsToIt()
    {
        _push.Subscribe(MemberId);

        var result = await SendTestAsync();

        result.Value.Should().Be(new PushDelivery(1, 0));
        _push.Sender.Sent.Should().ContainSingle().Which.Payload.Url.Should().Be("/profile");
    }

    [Fact]
    public async Task Given_NoKeys_When_SendingATest_Then_ReturnsNotConfigured()
    {
        _push.Sender.PublicKey = null;

        var result = await SendTestAsync();

        result.Error.Should().Be(PushErrors.NotConfigured());
        _push.Sender.Sent.Should().BeEmpty();
    }
}
