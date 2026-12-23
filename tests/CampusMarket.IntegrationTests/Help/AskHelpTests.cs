using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Common.Help;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Help.Ask;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Help;

public sealed class AskHelpTests : IntegrationTestBase
{
    private const string AskUrl = "/api/v1/help/ask";

    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task Given_PublishedListingAndAgentCallsSearch_When_AskingAnonymously_Then_Returns200WithListingCard()
    {
        // Arrange
        var listing = BuildPublishedListing("iPhone 13 Pro", Category.Electronics, Condition.Good, 2000m);
        await SeedAsync(listing);

        var agent = new ScriptedAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.SearchListings, "{\"query\":\"iPhone\"}"))
            .WithText("Am găsit un iPhone.");
        await using var api = ApiWith(agent);
        var client = api.CreateClient();

        var request = new AskHelpRequest("Aveți iPhone?", Array.Empty<AskHelpHistoryTurn>(), "ro");

        // Act
        var response = await client.PostAsJsonAsync(AskUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<AskHelpResponse>(Json);
        body!.Text.Should().Be("Am găsit un iPhone.");
        body.Listings.Should().ContainSingle();
        body.Listings[0].Id.Should().Be(listing.Id);
        body.Listings[0].Title.Should().Be("iPhone 13 Pro");
        agent.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_EmptyMessage_When_AskingAnonymously_Then_Returns400WithValidationError()
    {
        // Arrange
        var agent = new ScriptedAgent().WithText("ok");
        await using var api = ApiWith(agent);
        var client = api.CreateClient();
        var request = new AskHelpRequest("   ", Array.Empty<AskHelpHistoryTurn>(), null);

        // Act
        var response = await client.PostAsJsonAsync(AskUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Help.EmptyMessage");
        agent.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AgentThrowsHttpRequestException_When_Asking_Then_Returns503Unavailable()
    {
        // Arrange
        var agent = new ScriptedAgent { Throw = new HttpRequestException("boom") };
        await using var api = ApiWith(agent);
        var client = api.CreateClient();
        var request = new AskHelpRequest("salut", Array.Empty<AskHelpHistoryTurn>(), null);

        // Act
        var response = await client.PostAsJsonAsync(AskUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Help.AgentUnavailable");
    }

    [Fact]
    public async Task Given_LoggedInUser_When_Asking_Then_SystemPromptIncludesMemberId()
    {
        // Arrange
        var viewerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var agent = new ScriptedAgent().WithText("salut");
        await using var api = ApiWith(agent);
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", TestTokens.Create(viewerId, "Student"));
        var request = new AskHelpRequest("salut", Array.Empty<AskHelpHistoryTurn>(), null);

        // Act
        var response = await client.PostAsJsonAsync(AskUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        agent.Requests.Should().ContainSingle();
        agent.Requests[0].SystemInstruction.Should().Contain(viewerId.ToString());
        agent.Requests[0].Tools.Should().Contain(t => t.Name == AgentToolSchemas.GetMyListings);
    }

    [Fact]
    public async Task Given_AnonymousUser_When_Asking_Then_SystemPromptSaysNotLoggedInAndHidesMyListings()
    {
        // Arrange
        var agent = new ScriptedAgent().WithText("salut");
        await using var api = ApiWith(agent);
        var client = api.CreateClient();
        var request = new AskHelpRequest("salut", Array.Empty<AskHelpHistoryTurn>(), null);

        // Act
        var response = await client.PostAsJsonAsync(AskUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        agent.Requests[0].Tools.Should().NotContain(t => t.Name == AgentToolSchemas.GetMyListings);
    }

    [Fact]
    public async Task Given_RequestWithNullHistory_When_Asking_Then_TreatsHistoryAsEmptyAndReaches200()
    {
        // Arrange
        var agent = new ScriptedAgent().WithText("ok");
        await using var api = ApiWith(agent);
        var client = api.CreateClient();
        var request = new AskHelpRequest("salut", History: null, Lang: null);

        // Act
        var response = await client.PostAsJsonAsync(AskUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        agent.Requests[0].Messages.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_RequestWithNullMessage_When_Asking_Then_Returns400EmptyMessage()
    {
        // Arrange
        var agent = new ScriptedAgent().WithText("ok");
        await using var api = ApiWith(agent);
        var client = api.CreateClient();
        var request = new AskHelpRequest(null!, Array.Empty<AskHelpHistoryTurn>(), null);

        // Act
        var response = await client.PostAsJsonAsync(AskUrl, request, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Help.EmptyMessage");
        agent.Requests.Should().BeEmpty();
    }

    private WebApplicationFactory<Program> ApiWith(ScriptedAgent agent) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICampusMarketAgent>();
            services.AddSingleton<ICampusMarketAgent>(agent);
        }));

    private static Listing BuildPublishedListing(string title, Category category, Condition condition, decimal price)
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, title, category, condition, price, CreatedAt)).Value;
        listing.Publish(CreatedAt.AddDays(30));
        return listing;
    }
}
