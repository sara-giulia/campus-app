using System.Net;
using System.Net.Http.Json;
using System.Text;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches;
using CampusMarket.Api.Features.SavedSearches.CreateSavedSearch;
using CampusMarket.Api.Features.SavedSearches.GetMySavedSearches;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.SavedSearches;

// POST, GET and DELETE /api/v1/members/me/saved-searches, and the match rows written on create and removed by the cascades.
public sealed class SavedSearchesTests : IntegrationTestBase
{
    private const string Url = "/api/v1/members/me/saved-searches";
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Member _ana = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
    private readonly Member _ion = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;

    private static readonly CreateSavedSearchRequest CalculatorRequest =
        new("  Calculator  ", Category.Electronics, Condition.Good, 10m, 100m);

    private static SavedSearch SearchOf(Member member, string keyword, DateTimeOffset createdAt) =>
        SavedSearch.Create(new SavedSearch.NewSavedSearch(member.Id, keyword, null, null, null, null, createdAt)).Value;

    private Task<int> CountSearchesAsync() => QueryDbAsync(db => db.Set<SavedSearch>().CountAsync());

    private Task<List<SavedSearchMatch>> MatchesAsync() =>
        QueryDbAsync(db => db.Set<SavedSearchMatch>().AsNoTracking().ToListAsync());

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)status);
        problem.Code.Should().Be(code);
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("GET", "")]
    [InlineData("DELETE", "/00000000-0000-0000-0000-000000000001")]
    public async Task Given_NoToken_When_CallingSavedSearches_Then_Returns401ProblemDetailsAndChangesNothing(string method, string suffix)
    {
        // Arrange
        await SeedAsync(_ana, SearchOf(_ana, "Manual", CreatedAt));
        using var request = new HttpRequestMessage(new HttpMethod(method), Url + suffix);

        // Act
        var response = await Client.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)HttpStatusCode.Unauthorized);
        problem.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(Url + suffix);

        (await CountSearchesAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Given_ValidCriteria_When_CreatingSavedSearch_Then_Returns201AndSavesTrimmedSearch()
    {
        // Arrange
        await SeedAsync(_ana);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.PostAsJsonAsync(Url, CalculatorRequest, Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location!.ToString().Should().EndWith(Url);

        var raw = await response.Content.ReadAsStringAsync();
        raw.Should().Contain("\"category\":\"Electronics\"").And.Contain("\"condition\":\"Good\"");

        var body = await response.Content.ReadFromJsonAsync<SavedSearchResponse>(Json);
        body!.Id.Should().NotBeEmpty();
        body.Keyword.Should().Be("Calculator");
        body.Category.Should().Be(Category.Electronics);
        body.Condition.Should().Be(Condition.Good);
        body.MinPrice.Should().Be(10m);
        body.MaxPrice.Should().Be(100m);

        var saved = await QueryDbAsync(db => db.Set<SavedSearch>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(body.Id);
        saved.MemberId.Should().Be(_ana.Id);
        saved.Keyword.Should().Be("Calculator");
        saved.Category.Should().Be(Category.Electronics);
        saved.Condition.Should().Be(Condition.Good);
        saved.MinPrice.Should().Be(10m);
        saved.MaxPrice.Should().Be(100m);
        saved.CreatedAt.Should().Be(body.CreatedAt.ToMicroseconds());
        (await MatchesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ListingsAlreadyPublished_When_CreatingSavedSearch_Then_RecordsOnlyTheMatchingListingOfAnotherMemberWithoutNotification()
    {
        // Arrange
        var matching = ExpiryListings.Active(_ion.Id, "Calculator Casio", Category.Electronics);
        var own = ExpiryListings.Active(_ana.Id, "Calculator vechi", Category.Electronics);
        var draft = Listing.Create(new Listing.NewListing(_ion.Id, "Calculator nou", Category.Electronics, Condition.Good, 50m, CreatedAt)).Value;
        var other = ExpiryListings.Active(_ion.Id, "Manual POO");
        await SeedAsync(_ana, _ion, matching, own, draft, other);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.PostAsJsonAsync(Url, new CreateSavedSearchRequest("calculator", null, null, null, null), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<SavedSearchResponse>(Json);

        var match = (await MatchesAsync()).Should().ContainSingle().Subject;
        match.SavedSearchId.Should().Be(body!.Id);
        match.ListingId.Should().Be(matching.Id);
        match.MatchedAt.Should().Be(body.CreatedAt.ToMicroseconds());
        (await QueryDbAsync(db => db.Set<Notification>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_MatchingListingsOfSuspendedAndBlockedSellers_When_CreatingSavedSearch_Then_RecordsNoMatch()
    {
        // Arrange
        var elena = Member.Create("Elena Radu", "elena@student.ro", CreatedAt).Value;
        elena.Suspend(AdminId, "Spam", null, DateTimeOffset.UtcNow.AddMinutes(-5));
        var ofSuspended = ExpiryListings.Active(elena.Id, "Calculator Casio", Category.Electronics);
        var ofBlocked = ExpiryListings.Active(_ion.Id, "Calculator Texas", Category.Electronics);
        var block = MemberBlock.Create(_ana.Id, _ion.Id, CreatedAt).Value;
        await SeedAsync(_ana, _ion, elena, ofSuspended, ofBlocked, block);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.PostAsJsonAsync(Url, new CreateSavedSearchRequest("calculator", null, null, null, null), Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<SavedSearchResponse>(Json);
        body!.Keyword.Should().Be("calculator");

        (await CountSearchesAsync()).Should().Be(1);
        (await MatchesAsync()).Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, null, null, "SavedSearch.NoCriteria")]
    [InlineData("   ", null, null, "SavedSearch.NoCriteria")]
    [InlineData(null, -1.0, null, "SavedSearch.InvalidPrice")]
    [InlineData(null, null, -1.0, "SavedSearch.InvalidPrice")]
    [InlineData(null, 100.0, 10.0, "SavedSearch.InvalidPriceRange")]
    public async Task Given_InvalidCriteria_When_CreatingSavedSearch_Then_Returns400AndSavesNothing(
        string? keyword, double? minPrice, double? maxPrice, string code)
    {
        // Arrange
        await SeedAsync(_ana);
        AuthenticateAs(_ana.Id);
        var request = new CreateSavedSearchRequest(keyword, null, null, (decimal?)minPrice, (decimal?)maxPrice);

        // Act
        var response = await Client.PostAsJsonAsync(Url, request, Json);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.BadRequest, code);
        (await CountSearchesAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_KeywordOf101CharactersAfterTrim_When_CreatingSavedSearch_Then_Returns400AndSavesNothing()
    {
        // Arrange
        await SeedAsync(_ana);
        AuthenticateAs(_ana.Id);
        var request = new CreateSavedSearchRequest($"  {new string('a', 101)}  ", null, null, null, null);

        // Act
        var response = await Client.PostAsJsonAsync(Url, request, Json);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "SavedSearch.KeywordTooLong");
        (await CountSearchesAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_MemberWith20Searches_When_CreatingAnother_Then_Returns400AndKeeps20()
    {
        // Arrange
        await SeedAsync(_ana);
        await SeedAsync(Enumerable.Range(1, SavedSearch.MaxPerMember)
            .Select(i => (object)SearchOf(_ana, $"carte {i}", CreatedAt.AddMinutes(i)))
            .ToArray());
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.PostAsJsonAsync(Url, CalculatorRequest, Json);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "SavedSearch.LimitReached");
        (await CountSearchesAsync()).Should().Be(SavedSearch.MaxPerMember);
    }

    [Fact]
    public async Task Given_UnknownCategoryText_When_CreatingSavedSearch_Then_Returns400ProblemDetailsAndSavesNothing()
    {
        // Arrange
        await SeedAsync(_ana);
        AuthenticateAs(_ana.Id);
        using var content = new StringContent("""{ "keyword": "masa", "category": "Furniture" }""", Encoding.UTF8, "application/json");

        // Act
        var response = await Client.PostAsync(Url, content);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)HttpStatusCode.BadRequest);
        problem.Code.Should().Be("Request.Invalid");
        problem.Instance.Should().Be(Url);

        (await CountSearchesAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_SameCriteriaWithKeywordInAnotherCase_When_CreatingSavedSearch_Then_Returns409AndKeepsTheFirst()
    {
        // Arrange
        var existing = SavedSearch.Create(new SavedSearch.NewSavedSearch(_ana.Id, "Calculator", Category.Electronics, Condition.Good, 10m, 100m, CreatedAt)).Value;
        await SeedAsync(_ana, existing);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.PostAsJsonAsync(Url, CalculatorRequest with { Keyword = "CALCULATOR" }, Json);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.Conflict, "SavedSearch.AlreadyExists");

        var saved = await QueryDbAsync(db => db.Set<SavedSearch>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(existing.Id);
        saved.Keyword.Should().Be("Calculator");
    }

    [Fact]
    public async Task Given_MemberNotInDatabase_When_CreatingSavedSearch_Then_Returns404AndSavesNothing()
    {
        // Arrange
        await SeedAsync(_ion);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.PostAsJsonAsync(Url, CalculatorRequest, Json);

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Member.NotFound");
        (await CountSearchesAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_SearchesOfTwoMembers_When_GettingMySavedSearches_Then_Returns200WithOnlyMineNewestFirst()
    {
        // Arrange
        var older = SavedSearch.Create(new SavedSearch.NewSavedSearch(_ana.Id, "Manual", Category.Textbook, Condition.Worn, 5m, 30m, CreatedAt)).Value;
        var newer = SearchOf(_ana, "Calculator", CreatedAt.AddHours(1));
        var ions = SearchOf(_ion, "Notite", CreatedAt.AddHours(2));
        await SeedAsync(_ana, _ion, older, newer, ions);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetMySavedSearchesResponse>(Json);
        body!.Count.Should().Be(2);
        body.Items.Select(i => i.Id).Should().Equal(newer.Id, older.Id);
        body.Items[1].Should().Be(new SavedSearchResponse(older.Id, "Manual", Category.Textbook, Condition.Worn, 5m, 30m, CreatedAt));

        (await CountSearchesAsync()).Should().Be(3);
    }

    [Fact]
    public async Task Given_OwnSearchWithMatches_When_DeletingIt_Then_Returns204AndRemovesSearchAndMatches()
    {
        // Arrange
        var listing = ExpiryListings.Active(_ion.Id, "Manual POO");
        var search = SearchOf(_ana, "Manual", CreatedAt);
        var match = SavedSearchMatch.Create(search.Id, listing.Id, CreatedAt);
        await SeedAsync(_ana, _ion, listing, search, match);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.DeleteAsync($"{Url}/{search.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        (await CountSearchesAsync()).Should().Be(0);
        (await MatchesAsync()).Should().BeEmpty();
        (await QueryDbAsync(db => db.Set<Listing>().AnyAsync(l => l.Id == listing.Id))).Should().BeTrue();
    }

    [Fact]
    public async Task Given_SearchOfAnotherMember_When_DeletingIt_Then_Returns404AndKeepsIt()
    {
        // Arrange
        var ions = SearchOf(_ion, "Notite", CreatedAt);
        await SeedAsync(_ana, _ion, ions);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.DeleteAsync($"{Url}/{ions.Id}");

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.NotFound, "SavedSearch.NotFound");

        var saved = await QueryDbAsync(db => db.Set<SavedSearch>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(ions.Id);
        saved.MemberId.Should().Be(_ion.Id);
    }

    [Fact]
    public async Task Given_UnknownId_When_DeletingSavedSearch_Then_Returns404AndKeepsMySearch()
    {
        // Arrange
        var search = SearchOf(_ana, "Manual", CreatedAt);
        await SeedAsync(_ana, search);
        AuthenticateAs(_ana.Id);

        // Act
        var response = await Client.DeleteAsync($"{Url}/{Guid.NewGuid()}");

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.NotFound, "SavedSearch.NotFound");

        var saved = await QueryDbAsync(db => db.Set<SavedSearch>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(search.Id);
    }

    [Fact]
    public async Task Given_SearchAlreadyDeleted_When_DeletingItAgain_Then_Returns404()
    {
        // Arrange: the first delete succeeds.
        var search = SearchOf(_ana, "Manual", CreatedAt);
        await SeedAsync(_ana, search);
        AuthenticateAs(_ana.Id);
        var first = await Client.DeleteAsync($"{Url}/{search.Id}");
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Act
        var response = await Client.DeleteAsync($"{Url}/{search.Id}");

        // Assert
        await AssertErrorAsync(response, HttpStatusCode.NotFound, "SavedSearch.NotFound");
        (await CountSearchesAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_MatchedListing_When_SellerDeletesTheListing_Then_ItsMatchesGoAndTheSearchStays()
    {
        // Arrange
        var listing = ExpiryListings.Active(_ion.Id, "Manual POO");
        var search = SearchOf(_ana, "Manual", CreatedAt);
        await SeedAsync(_ana, _ion, listing, search, SavedSearchMatch.Create(search.Id, listing.Id, CreatedAt));
        AuthenticateAs(_ion.Id);

        // Act
        var response = await Client.DeleteAsync($"/api/v1/listings/{listing.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        (await MatchesAsync()).Should().BeEmpty();
        var saved = await QueryDbAsync(db => db.Set<SavedSearch>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(search.Id);
    }
}
