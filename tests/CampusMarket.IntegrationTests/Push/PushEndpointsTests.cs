using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Push;
using CampusMarket.Api.Features.Conversations;
using CampusMarket.Api.Features.Push;
using CampusMarket.Api.Features.Push.GetPushPublicKey;
using CampusMarket.Api.Features.Push.SubscribePush;
using CampusMarket.Api.Features.Push.UnsubscribePush;
using CampusMarket.IntegrationTests.Infrastructure;
using CampusMarket.UnitTests.Fakes;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static CampusMarket.IntegrationTests.Offers.OfferTestData;

namespace CampusMarket.IntegrationTests.Push;

public sealed class PushEndpointsTests : IntegrationTestBase
{
    private const string PublicKeyUrl = "/api/v1/push/public-key";
    private const string SubscriptionsUrl = "/api/v1/push/subscriptions";
    private const string TestUrl = "/api/v1/push/test";
    private const string Endpoint = "https://push.example.com/send/abc";

    private readonly Member _seller = NewMember("Ion Ionescu", "ion@student.ro");
    private readonly Member _buyer = NewMember("Ana Popescu", "ana@student.ro");
    private readonly FakePushSender _sender = new();

    private WebApplicationFactory<Program> WithFakeSender() => Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPushSender>();
            services.AddSingleton<IPushSender>(_sender);
        }));

    private static PushSubscription Subscription(Member member) =>
        PushSubscription.Create(member.Id, Endpoint, "p256dh-key", "auth-key", CreatedAt).Value;

    private Task<List<PushSubscription>> SavedAsync() =>
        QueryDbAsync(db => db.PushSubscriptions.AsNoTracking().ToListAsync());

    // The real sender, with the empty keys of the test host.
    [Theory]
    [InlineData("GET", PublicKeyUrl)]
    [InlineData("POST", TestUrl)]
    public async Task Given_NoKeys_When_CallingPush_Then_Returns503NotConfigured(string method, string url)
    {
        await SeedAsync(_seller);
        AuthenticateAs(_seller.Id);

        var response = await Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Push.NotConfigured");
    }

    [Fact]
    public async Task Given_ConfiguredPush_When_GettingThePublicKeyAnonymously_Then_Returns200()
    {
        await using var app = WithFakeSender();

        var body = await app.CreateClient().GetFromJsonAsync<GetPushPublicKeyResponse>(PublicKeyUrl, Json);

        body!.PublicKey.Should().Be("test-public-key");
    }

    [Fact]
    public async Task Given_Member_When_SubscribingTwice_Then_Returns204AndKeepsOneRow()
    {
        await SeedAsync(_seller);
        AuthenticateAs(_seller.Id);

        var first = await Client.PostAsJsonAsync(SubscriptionsUrl, new SubscribePushRequest(Endpoint, "one", "auth"));
        var second = await Client.PostAsJsonAsync(SubscriptionsUrl, new SubscribePushRequest(Endpoint, "two", "auth"));

        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var saved = (await SavedAsync()).Should().ContainSingle().Subject;
        saved.MemberId.Should().Be(_seller.Id);
        saved.P256dh.Should().Be("two");
    }

    [Fact]
    public async Task Given_InvalidEndpoint_When_Subscribing_Then_Returns400()
    {
        await SeedAsync(_seller);
        AuthenticateAs(_seller.Id);

        var response = await Client.PostAsJsonAsync(SubscriptionsUrl, new SubscribePushRequest("nope", "key", "auth"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Push.InvalidEndpoint");
        (await SavedAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OwnSubscription_When_Unsubscribing_Then_Returns204AndDeletesIt()
    {
        await SeedAsync(_seller, Subscription(_seller));
        AuthenticateAs(_seller.Id);

        var response = await Client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, SubscriptionsUrl)
        {
            Content = JsonContent.Create(new UnsubscribePushRequest(Endpoint))
        });

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SavedAsync()).Should().BeEmpty();
    }

    [Theory]
    [InlineData("POST", SubscriptionsUrl)]
    [InlineData("DELETE", SubscriptionsUrl)]
    [InlineData("POST", TestUrl)]
    public async Task Given_NoToken_When_CallingPush_Then_Returns401(string method, string url)
    {
        var response = await Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = JsonContent.Create(new SubscribePushRequest(Endpoint, "key", "auth"))
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(PushSendResult.Sent, 1, 0)]
    [InlineData(PushSendResult.Gone, 0, 1)]
    public async Task Given_ASubscription_When_SendingATest_Then_AGoneSubscriptionIsDeleted(
        PushSendResult result, int sent, int removed)
    {
        await SeedAsync(_seller, Subscription(_seller));
        _sender.Result = result;
        await using var app = WithFakeSender();

        var response = await TestHelpers.LoggedInClient(app, _seller.Id).PostAsync(TestUrl, null);

        (await response.Content.ReadFromJsonAsync<PushDelivery>(Json)).Should().Be(new PushDelivery(sent, removed));
        (await SavedAsync()).Should().HaveCount(1 - removed);
    }

    [Fact]
    public async Task Given_NoSubscriptions_When_SendingATest_Then_Returns200WithNothingSent()
    {
        await SeedAsync(_seller);
        await using var app = WithFakeSender();

        var response = await TestHelpers.LoggedInClient(app, _seller.Id).PostAsync(TestUrl, null);

        (await response.Content.ReadFromJsonAsync<PushDelivery>(Json)).Should().Be(new PushDelivery(0, 0));
    }

    [Theory]
    [InlineData(PushSendResult.Sent, false)]
    [InlineData(PushSendResult.Gone, false)]
    [InlineData(PushSendResult.Sent, true)]
    public async Task Given_SubscribedSeller_When_BuyerWrites_Then_Returns201WhateverPushDoes(
        PushSendResult result, bool pushThrows)
    {
        var listing = ActiveListing(_seller.Id);
        var conversation = Conversation.Start(_buyer.Id, listing, "Mai e disponibil?", CreatedAt).Value;
        await SeedAsync(_seller, _buyer, listing, conversation, Subscription(_seller));
        _sender.Result = result;
        _sender.Throw = pushThrows ? new HttpRequestException("down") : null;
        await using var app = WithFakeSender();

        var response = await TestHelpers.LoggedInClient(app, _buyer.Id).PostAsJsonAsync(
            $"/api/v1/conversations/{conversation.Id}/messages", new SendMessageRequest("Salut"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        _sender.Sent.Should().ContainSingle().Which.MemberId.Should().Be(_seller.Id);
        (await QueryDbAsync(db => db.Set<Message>().CountAsync())).Should().Be(2);
        (await SavedAsync()).Should().HaveCount(result == PushSendResult.Gone ? 0 : 1);
    }
}
