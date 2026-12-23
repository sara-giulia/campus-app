using CampusMarket.Api.Common.Help;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Help.Ask;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Help.Ask;

public class AskHelpHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static readonly Guid ViewerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid OtherSellerId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly IReadOnlyList<AskHelpHistoryTurn> NoHistory = Array.Empty<AskHelpHistoryTurn>();

    [Fact]
    public async Task Given_EmptyMessage_When_Handling_Then_ReturnsValidationError()
    {
        var handler = BuildHandler();
        var query = new AskHelpQuery("   ", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("Help.EmptyMessage", "The message is empty.", ErrorType.Validation));
    }

    [Fact]
    public async Task Given_NullMessage_When_Handling_Then_ReturnsValidationError()
    {
        var handler = BuildHandler();
        var query = new AskHelpQuery(null!, NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Help.EmptyMessage");
    }

    [Fact]
    public async Task Given_MessageOver2000Characters_When_Handling_Then_ReturnsValidationError()
    {
        var handler = BuildHandler();
        var query = new AskHelpQuery(new string('a', 2001), NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("Help.MessageTooLong", "The message must be at most 2000 characters.", ErrorType.Validation));
    }

    [Fact]
    public async Task Given_MessageOfExactly2000Characters_When_Handling_Then_ReachesTheAgent()
    {
        var agent = new FakeCampusMarketAgent().WithText("ok");
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery(new string('a', 2000), NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        agent.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_AgentReturnsTextDirectly_When_Handling_Then_ReturnsThatTextAndNoListings()
    {
        var agent = new FakeCampusMarketAgent().WithText("  Salut! Îți pot explica cum publici un anunț.  ");
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery("Cum public?", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Text.Should().Be("Salut! Îți pot explica cum publici un anunț.");
        result.Value.Listings.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_LoggedInUser_When_Handling_Then_ExposesMyListingsToolToAgent()
    {
        var agent = new FakeCampusMarketAgent().WithText("ok");
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery("hi", NoHistory, ViewerId, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        var tools = agent.Requests[0].Tools.Select(t => t.Name);
        tools.Should().Contain(AgentToolSchemas.GetMyListings);
    }

    [Fact]
    public async Task Given_AnonymousUser_When_Handling_Then_HidesMyListingsToolFromAgent()
    {
        var agent = new FakeCampusMarketAgent().WithText("ok");
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery("hi", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        var tools = agent.Requests[0].Tools.Select(t => t.Name);
        tools.Should().NotContain(AgentToolSchemas.GetMyListings);
    }

    [Fact]
    public async Task Given_History_When_Handling_Then_PassesHistoryToAgentWithRoles()
    {
        var agent = new FakeCampusMarketAgent().WithText("ok");
        var handler = BuildHandler(agent);
        var history = new List<AskHelpHistoryTurn>
        {
            new(AskHelpHistoryRole.User, "Hello"),
            new(AskHelpHistoryRole.Assistant, "Hi"),
        };
        var query = new AskHelpQuery("What now?", history, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        var messages = agent.Requests[0].Messages;
        messages.Should().HaveCount(3);
        messages[0].Role.Should().Be(AgentMessageRole.User);
        messages[0].Text.Should().Be("Hello");
        messages[1].Role.Should().Be(AgentMessageRole.Model);
        messages[1].Text.Should().Be("Hi");
        messages[2].Role.Should().Be(AgentMessageRole.User);
        messages[2].Text.Should().Be("What now?");
    }

    [Fact]
    public async Task Given_HistoryTurnWithNullText_When_Handling_Then_PassesEmptyStringToAgent()
    {
        var agent = new FakeCampusMarketAgent().WithText("ok");
        var handler = BuildHandler(agent);
        var history = new List<AskHelpHistoryTurn>
        {
            new(AskHelpHistoryRole.User, null!),
        };
        var query = new AskHelpQuery("salut", history, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[0].Messages[0].Text.Should().Be(string.Empty);
    }

    [Fact]
    public async Task Given_PublishedListingMatchesText_When_AgentCallsSearch_Then_ReturnsCardAndLoopsBack()
    {
        var listing = BuildPublishedListing(OtherSellerId, "iPhone 13 Pro", Category.Electronics, Condition.Good, 2000m, Now);
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.SearchListings, "{\"query\":\"iPhone\"}"))
            .WithText("Am găsit un iPhone 13 Pro.");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("Aveți iPhone 13?", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Text.Should().Be("Am găsit un iPhone 13 Pro.");
        result.Value.Listings.Should().ContainSingle();
        result.Value.Listings[0].Id.Should().Be(listing.Id);
        result.Value.Listings[0].Title.Should().Be("iPhone 13 Pro");
        result.Value.Listings[0].Category.Should().Be(Category.Electronics);
        result.Value.Listings[0].Price.Should().Be(2000m);
        agent.CallCount.Should().Be(2);
    }

    [Fact]
    public async Task Given_SearchFiltersPassed_When_AgentCallsSearch_Then_AppliesCategoryAndPriceRange()
    {
        var inside = BuildPublishedListing(OtherSellerId, "Laptop X", Category.Electronics, Condition.Good, 1500m, Now);
        var outsideCategory = BuildPublishedListing(OtherSellerId, "Laptop Y", Category.Textbook, Condition.Good, 1500m, Now);
        var outsidePrice = BuildPublishedListing(OtherSellerId, "Laptop Z", Category.Electronics, Condition.Good, 500m, Now);
        var repo = new FakeListingRepository();
        repo.Items[inside.Id] = inside;
        repo.Items[outsideCategory.Id] = outsideCategory;
        repo.Items[outsidePrice.Id] = outsidePrice;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(
                AgentToolSchemas.SearchListings,
                "{\"query\":\"laptop\",\"category\":\"Electronics\",\"minPrice\":1000,\"maxPrice\":3000}"))
            .WithText("Iată.");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("Laptop?", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Listings.Should().ContainSingle();
        result.Value.Listings[0].Id.Should().Be(inside.Id);
    }

    [Fact]
    public async Task Given_DraftAndHiddenListings_When_AgentCallsSearch_Then_OnlyActiveOnesComeBack()
    {
        var draft = Listing.Create(new Listing.NewListing(OtherSellerId, "iPhone draft", Category.Electronics, Condition.Good, 2000m, Now)).Value;
        var active = BuildPublishedListing(OtherSellerId, "iPhone activ", Category.Electronics, Condition.Good, 2000m, Now);
        var repo = new FakeListingRepository();
        repo.Items[draft.Id] = draft;
        repo.Items[active.Id] = active;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.SearchListings, "{\"query\":\"iPhone\"}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("iPhone?", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Listings.Should().ContainSingle();
        result.Value.Listings[0].Id.Should().Be(active.Id);
    }

    [Fact]
    public async Task Given_SearchListingsWithInvalidCategory_When_Handling_Then_IgnoresFilterAndStillMatches()
    {
        var listing = BuildPublishedListing(OtherSellerId, "Laptop X", Category.Electronics, Condition.Good, 1500m, Now);
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.SearchListings, "{\"query\":\"laptop\",\"category\":\"NotACategory\"}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("hi", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Listings.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_SearchListingsWithEmptyQuery_When_Handling_Then_SendsErrorToAgentWithoutHittingRepo()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.SearchListings, "{\"query\":\"  \"}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("hi", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        repo.GetAllCount.Should().Be(0);
        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("query is required");
    }

    [Fact]
    public async Task Given_GetSimilarListings_When_Handling_Then_ReturnsSameCategoryClosestPriceExceptTarget()
    {
        var target = BuildPublishedListing(OtherSellerId, "Target", Category.Electronics, Condition.Good, 1000m, Now);
        var closePrice = BuildPublishedListing(OtherSellerId, "Close", Category.Electronics, Condition.Good, 1100m, Now);
        var farPrice = BuildPublishedListing(OtherSellerId, "Far", Category.Electronics, Condition.Good, 3000m, Now);
        var otherCategory = BuildPublishedListing(OtherSellerId, "Book", Category.Textbook, Condition.Good, 1100m, Now);
        var repo = new FakeListingRepository();
        repo.Items[target.Id] = target;
        repo.Items[closePrice.Id] = closePrice;
        repo.Items[farPrice.Id] = farPrice;
        repo.Items[otherCategory.Id] = otherCategory;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetSimilarListings, $"{{\"listingId\":\"{target.Id}\"}}"))
            .WithText("iată asemănătoare");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("altele?", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Listings.Select(l => l.Id).Should().Equal(closePrice.Id, farPrice.Id);
    }

    [Fact]
    public async Task Given_GetSimilarListingsWithInvalidGuid_When_Handling_Then_SendsErrorToAgentWithoutHittingRepo()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetSimilarListings, "{\"listingId\":\"not-a-guid\"}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("altele?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        repo.GetAllCount.Should().Be(0);
        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("must be a GUID");
    }

    [Fact]
    public async Task Given_GetSimilarListingsOnUnknownId_When_Handling_Then_SendsNotFoundToAgent()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetSimilarListings, $"{{\"listingId\":\"{Guid.NewGuid()}\"}}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("altele?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("not found");
    }

    [Fact]
    public async Task Given_LoggedInUserAsksForMyListings_When_Handling_Then_ReturnsOnlyTheirActiveListings()
    {
        var mine = BuildPublishedListing(ViewerId, "My book", Category.Textbook, Condition.Good, 10m, Now);
        var others = BuildPublishedListing(OtherSellerId, "Other book", Category.Textbook, Condition.Good, 10m, Now);
        var repo = new FakeListingRepository();
        repo.Items[mine.Id] = mine;
        repo.Items[others.Id] = others;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetMyListings, "{}"))
            .WithText("iată");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("ale mele?", NoHistory, ViewerId, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Listings.Should().ContainSingle();
        result.Value.Listings[0].Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task Given_AnonymousAsksForMyListings_When_Handling_Then_TellsAgentToLogIn()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetMyListings, "{}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("ale mele?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("not logged in");
    }

    [Fact]
    public async Task Given_GetListingDetailsOnActiveListing_When_Handling_Then_ReturnsDetailsAndCard()
    {
        var listing = BuildPublishedListing(OtherSellerId, "Scaun ergonomic", Category.Other, Condition.Good, 500m, Now);
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetListingDetails, $"{{\"listingId\":\"{listing.Id}\"}}"))
            .WithText("iată detalii");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("detalii?", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Listings.Should().ContainSingle();
        result.Value.Listings[0].Id.Should().Be(listing.Id);
    }

    [Fact]
    public async Task Given_GetListingDetailsOnDraft_When_Handling_Then_DoesNotSurfaceCard()
    {
        var draft = Listing.Create(new Listing.NewListing(OtherSellerId, "Draft", null, null, null, Now)).Value;
        var repo = new FakeListingRepository();
        repo.Items[draft.Id] = draft;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetListingDetails, $"{{\"listingId\":\"{draft.Id}\"}}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("detalii?", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Listings.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_GetListingDetailsWithInvalidGuid_When_Handling_Then_SendsErrorToAgent()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetListingDetails, "{\"listingId\":\"not-a-guid\"}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("detalii?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("must be a GUID");
    }

    [Fact]
    public async Task Given_GetListingDetailsOnUnknownId_When_Handling_Then_SendsNotFoundToAgent()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetListingDetails, $"{{\"listingId\":\"{Guid.NewGuid()}\"}}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("detalii?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("not found");
    }

    [Fact]
    public async Task Given_UnknownToolName_When_Handling_Then_SendsErrorBackToAgent()
    {
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall("make_sandwich", "{}"))
            .WithText("ok");
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery("ceva?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("Unknown tool").And.Contain("make_sandwich");
    }

    [Fact]
    public async Task Given_AgentThrowsHttpRequestException_When_Handling_Then_Returns503Unavailable()
    {
        var agent = new FakeCampusMarketAgent { ThrowOnCall = new HttpRequestException("gemini down") };
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery("salut", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unavailable);
        result.Error.Code.Should().Be("Help.AgentUnavailable");
    }

    [Fact]
    public async Task Given_AgentLoopsWithToolCalls_When_HittingMaxIterations_Then_ReturnsRomanianFallback()
    {
        var agent = new FakeCampusMarketAgent();
        for (var i = 0; i < 10; i++)
            agent.WithToolCalls(new AgentToolCall("make_sandwich", "{}"));
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery("salut", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Text.Should().Be("Nu știu.");
    }

    [Fact]
    public async Task Given_LangIsEnglish_When_HittingMaxIterations_Then_ReturnsEnglishFallback()
    {
        var agent = new FakeCampusMarketAgent();
        for (var i = 0; i < 10; i++)
            agent.WithToolCalls(new AgentToolCall("make_sandwich", "{}"));
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery("hi", NoHistory, null, "en");

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Text.Should().Be("I don't know.");
    }

    [Fact]
    public async Task Given_AgentReturnsEmptyText_When_Handling_Then_UsesFallbackText()
    {
        var agent = new FakeCampusMarketAgent().WithText("   ");
        var handler = BuildHandler(agent);
        var query = new AskHelpQuery("salut", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Text.Should().Be("Nu știu.");
    }

    [Fact]
    public async Task Given_SearchListingsArgsJsonIsNullLiteral_When_Handling_Then_FallsBackToEmptyArgsAndRequiresQuery()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.SearchListings, "null"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("hi", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        repo.GetAllCount.Should().Be(0);
        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("query is required");
    }

    [Fact]
    public async Task Given_GetSimilarArgsJsonIsNullLiteral_When_Handling_Then_FallsBackToEmptyArgsAndReportsGuid()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetSimilarListings, "null"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("altele?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        repo.GetAllCount.Should().Be(0);
        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("must be a GUID");
    }

    [Fact]
    public async Task Given_GetListingDetailsArgsJsonIsNullLiteral_When_Handling_Then_FallsBackToEmptyArgsAndReportsGuid()
    {
        var repo = new FakeListingRepository();
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetListingDetails, "null"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("detalii?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("must be a GUID");
    }

    [Fact]
    public async Task Given_GetSimilarOnDraftWithNoCategory_When_Handling_Then_SendsNotFoundToAgent()
    {
        var draft = Listing.Create(new Listing.NewListing(OtherSellerId, "Draft", null, null, null, Now)).Value;
        var repo = new FakeListingRepository();
        repo.Items[draft.Id] = draft;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetSimilarListings, $"{{\"listingId\":\"{draft.Id}\"}}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("altele?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("not found");
    }

    [Fact]
    public async Task Given_GetSimilarOnDraftWithCategoryButNoPrice_When_Handling_Then_SendsNotFoundToAgent()
    {
        var draft = Listing.Create(new Listing.NewListing(OtherSellerId, "Draft", Category.Electronics, Condition.Good, null, Now)).Value;
        var repo = new FakeListingRepository();
        repo.Items[draft.Id] = draft;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(new AgentToolCall(AgentToolSchemas.GetSimilarListings, $"{{\"listingId\":\"{draft.Id}\"}}"))
            .WithText("ok");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("altele?", NoHistory, null, null);

        _ = await handler.HandleAsync(query, CancellationToken.None);

        agent.Requests[1].Messages[^1].ToolResponse!.ResultJson.Should().Contain("not found");
    }

    [Fact]
    public async Task Given_TwoToolCallsReturnSameListing_When_Handling_Then_DeduplicatesCard()
    {
        var listing = BuildPublishedListing(OtherSellerId, "iPhone", Category.Electronics, Condition.Good, 2000m, Now);
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var agent = new FakeCampusMarketAgent()
            .WithToolCalls(
                new AgentToolCall(AgentToolSchemas.SearchListings, "{\"query\":\"iphone\"}"),
                new AgentToolCall(AgentToolSchemas.SearchListings, "{\"query\":\"iPhone\"}"))
            .WithText("gata");
        var handler = BuildHandler(agent, repo);
        var query = new AskHelpQuery("iPhone?", NoHistory, null, null);

        var result = await handler.HandleAsync(query, CancellationToken.None);

        result.Value.Listings.Should().ContainSingle();
    }

    private static Listing BuildPublishedListing(Guid sellerId, string title, Category category, Condition condition, decimal price, DateTimeOffset createdAt)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, category, condition, price, createdAt)).Value;
        listing.Publish(createdAt.AddDays(30));
        return listing;
    }

    private static AskHelpHandler BuildHandler(
        FakeCampusMarketAgent? agent = null,
        FakeListingRepository? listings = null)
    {
        agent ??= new FakeCampusMarketAgent().WithText("ok");
        listings ??= new FakeListingRepository();
        var options = Options.Create(new AgentOptions { ApiKey = "test", MaxToolIterations = 4 });
        return new AskHelpHandler(agent, listings, options);
    }
}
