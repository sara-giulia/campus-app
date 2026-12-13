using System.Net.Http.Json;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.Api.Features.Listings.GetSimilarListings;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using CampusMarket.Api.Common.Translation;

namespace CampusMarket.IntegrationTests.Listings;

// lang=en on the lists: the cached English title when it is fresh, the original otherwise, and never a call to the translator.
public sealed class ListingTranslationListsTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Member _seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
    private readonly CountingTranslator _translator = new();
    private Listing _fresh = null!;
    private Listing _stale = null!;
    private Listing _original = null!;
    private Listing _untranslated = null!;
    private Listing _target = null!;

    private Listing Active(string title, int minutesAgo)
    {
        var listing = Listing.Create(new Listing.NewListing(_seller.Id, title, Category.Textbook, Condition.Good, 50m, CreatedAt.AddMinutes(-minutesAgo), "Stare buna")).Value;
        listing.Publish(CreatedAt.AddDays(30));
        return listing;
    }

    // Four active listings (+ one more for the similar endpoint) with the four kinds of translation row.
    private async Task SeedListingsAsync()
    {
        _fresh = Active("Manual de algebra", 1);
        _stale = Active("Manual de geometrie", 2);
        _original = Active("Algebra book", 3);
        _untranslated = Active("Notite de analiza", 4);
        _target = Active("Manual de fizica", 5);
        await SeedAsync(_seller, _fresh, _stale, _original, _untranslated, _target);
        await SeedAsync(
            Row(_fresh, "Algebra textbook", "ro", ListingTranslation.HashOf(_fresh.Title, _fresh.Description)),
            Row(_stale, "Old geometry book", "ro", "hash-of-an-older-text"),
            Row(_original, "Algebra book", "en", ListingTranslation.HashOf(_original.Title, _original.Description)));
    }

    private static ListingTranslation Row(Listing listing, string title, string source, string hash) =>
        ListingTranslation.Create(listing.Id, "en", title, null, source, hash, CreatedAt);

    private HttpClient ClientWithCountingTranslator() =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ITranslator>();
            services.AddSingleton<ITranslator>(_translator);
        })).CreateClient();

    [Fact]
    public async Task Given_LangEn_When_ListingListings_Then_TitleIsEnglishOnlyWhereTheRowIsFresh()
    {
        await SeedListingsAsync();
        using var client = ClientWithCountingTranslator();

        var body = await client.GetFromJsonAsync<GetListingsResponse>("/api/v1/listings?lang=en", Json);

        body!.Items.ToDictionary(i => i.Id, i => i.Title).Should().BeEquivalentTo(new Dictionary<Guid, string>
        {
            [_fresh.Id] = "Algebra textbook",
            [_stale.Id] = "Manual de geometrie",
            [_original.Id] = "Algebra book",
            [_untranslated.Id] = "Notite de analiza",
            [_target.Id] = "Manual de fizica"
        });
        _translator.Calls.Should().Be(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?lang=ro")]
    public async Task Given_NoLangOrRo_When_ListingListings_Then_TitlesAreTheOriginals(string query)
    {
        await SeedListingsAsync();

        var body = await Client.GetFromJsonAsync<GetListingsResponse>($"/api/v1/listings{query}", Json);

        body!.Items.Single(i => i.Id == _fresh.Id).Title.Should().Be("Manual de algebra");
    }

    [Fact]
    public async Task Given_LangEn_When_Paging_Then_OrderCountsAndPagesAreTheSame()
    {
        await SeedListingsAsync();

        var plain = await Client.GetFromJsonAsync<GetListingsResponse>("/api/v1/listings?pageSize=2&page=2", Json);
        var english = await Client.GetFromJsonAsync<GetListingsResponse>("/api/v1/listings?pageSize=2&page=2&lang=en", Json);

        english!.Items.Select(i => i.Id).Should().Equal(plain!.Items.Select(i => i.Id));
        english.TotalCount.Should().Be(plain.TotalCount).And.Be(5);
        english.Count.Should().Be(plain.Count);
    }

    [Fact]
    public async Task Given_PlainAndEnglishQueries_When_ListingListings_Then_TheOutputCacheDoesNotMixThem()
    {
        await SeedListingsAsync();

        var plain = await Client.GetFromJsonAsync<GetListingsResponse>("/api/v1/listings", Json);
        var english = await Client.GetFromJsonAsync<GetListingsResponse>("/api/v1/listings?lang=en", Json);
        var plainAgain = await Client.GetFromJsonAsync<GetListingsResponse>("/api/v1/listings", Json);

        plain!.Items.Single(i => i.Id == _fresh.Id).Title.Should().Be("Manual de algebra");
        english!.Items.Single(i => i.Id == _fresh.Id).Title.Should().Be("Algebra textbook");
        plainAgain!.Items.Single(i => i.Id == _fresh.Id).Title.Should().Be("Manual de algebra");
    }

    [Fact]
    public async Task Given_LangEn_When_GettingSimilarListings_Then_TitleIsEnglishOnlyWhereTheRowIsFresh()
    {
        await SeedListingsAsync();
        using var client = ClientWithCountingTranslator();

        var body = await client.GetFromJsonAsync<GetSimilarListingsResponse>($"/api/v1/listings/{_target.Id}/similar?lang=en", Json);

        body!.Items.Should().NotBeEmpty();
        var titles = body.Items.ToDictionary(i => i.Id, i => i.Title);
        // Four candidates and at most five results: all of them are returned.
        titles.Should().BeEquivalentTo(new Dictionary<Guid, string>
        {
            [_fresh.Id] = "Algebra textbook",
            [_stale.Id] = "Manual de geometrie",
            [_original.Id] = "Algebra book",
            [_untranslated.Id] = "Notite de analiza"
        });
        _translator.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoLang_When_GettingSimilarListings_Then_TitlesAreTheOriginals()
    {
        await SeedListingsAsync();

        var body = await Client.GetFromJsonAsync<GetSimilarListingsResponse>($"/api/v1/listings/{_target.Id}/similar", Json);

        body!.Items.Select(i => i.Title).Should().NotContain("Algebra textbook");
    }
}
