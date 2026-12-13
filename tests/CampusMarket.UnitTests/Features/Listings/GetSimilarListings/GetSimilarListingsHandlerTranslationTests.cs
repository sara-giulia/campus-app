using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.GetSimilarListings;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GetSimilarListings;

public class GetSimilarListingsHandlerTranslationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = Guid.NewGuid();

    private readonly FakeListingRepository _repository = new();
    private readonly FakeSimilarListingsFinder _finder = new();
    private readonly FakeListingTranslationRepository _translations = new();
    private readonly GetSimilarListingsHandler _handler;
    private readonly Listing _target;
    private readonly Listing _translated;
    private readonly Listing _plain;

    public GetSimilarListingsHandlerTranslationTests()
    {
        _handler = new GetSimilarListingsHandler(_repository, _finder, new FakeMemberBlockRepository(),
            new FakeMemberRepository(), _translations, new FixedTimeProvider(Now));
        _target = Active("Manual de fizica", Now.AddHours(-3));
        _translated = Active("Manual de algebra", Now.AddHours(-1));
        _plain = Active("Notite de analiza", Now.AddHours(-2));
        _finder.SimilarityByTitle["Manual de algebra"] = 0.9;
        _finder.SimilarityByTitle["Notite de analiza"] = 0.5;
        _translations.Items.Add(ListingTranslation.Create(
            _translated.Id, "en", "Algebra textbook", null, "ro", ListingTranslation.HashOf(_translated.Title, _translated.Description), Now));
    }

    private Listing Active(string title, DateTimeOffset createdAt)
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, title, Category.Textbook, Condition.Good, 25m, createdAt, "Stare buna")).Value;
        listing.Publish(Now.AddDays(30));
        _repository.Items[listing.Id] = listing;
        return listing;
    }

    [Fact]
    public async Task Given_LangEn_When_GettingSimilar_Then_TitleIsEnglishWhenFreshAndOrderIsUnchanged()
    {
        var result = await _handler.HandleAsync(new GetSimilarListingsQuery(_target.Id, Lang: "en"), CancellationToken.None);

        result.Value.Items.Select(i => i.Title).Should().Equal("Algebra textbook", "Notite de analiza");
        result.Value.Items.Select(i => i.Id).Should().Equal(_translated.Id, _plain.Id);
    }

    [Fact]
    public async Task Given_NoLang_When_GettingSimilar_Then_TitlesAreTheOriginals()
    {
        var result = await _handler.HandleAsync(new GetSimilarListingsQuery(_target.Id), CancellationToken.None);

        result.Value.Items.Select(i => i.Title).Should().Equal("Manual de algebra", "Notite de analiza");
    }
}
