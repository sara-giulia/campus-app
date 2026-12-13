using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GetListings;

public class GetListingsHandlerTranslationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = Guid.NewGuid();

    private readonly FakeListingRepository _repository = new();
    private readonly FakeListingTranslationRepository _translations = new();
    private readonly GetListingsHandler _handler;
    private readonly Listing _translated;
    private readonly Listing _plain;

    public GetListingsHandlerTranslationTests()
    {
        _handler = new GetListingsHandler(_repository, new FakeSemanticSearch(), new FakeMemberBlockRepository(),
            new FakeMemberRepository(), _translations, new FixedTimeProvider(Now));
        _translated = Active("Manual de algebra", Now.AddHours(-1));
        _plain = Active("Notite de analiza", Now.AddHours(-2));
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
    public async Task Given_LangEn_When_Listing_Then_TitleIsEnglishWhenFreshAndOriginalOtherwise()
    {
        var result = await _handler.HandleAsync(new GetListingsQuery(Lang: "en"), CancellationToken.None);

        result.Value.Items.Select(i => i.Title).Should().Equal("Algebra textbook", "Notite de analiza");
        result.Value.Items.Select(i => i.Id).Should().Equal(_translated.Id, _plain.Id);
        result.Value.TotalCount.Should().Be(2);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ro")]
    public async Task Given_NoLangOrRo_When_Listing_Then_TitlesAreTheOriginals(string? lang)
    {
        var result = await _handler.HandleAsync(new GetListingsQuery(Lang: lang), CancellationToken.None);

        result.Value.Items.Select(i => i.Title).Should().Equal("Manual de algebra", "Notite de analiza");
    }

    [Fact]
    public async Task Given_ListingEditedAfterTranslation_When_ListingInEn_Then_TitleIsTheOriginal()
    {
        _translated.UpdateDetails(new Listing.ListingEdits("Manual de geometrie", Category.Textbook, Condition.Good, 25m, "Stare buna"));

        var result = await _handler.HandleAsync(new GetListingsQuery(Lang: "en"), CancellationToken.None);

        result.Value.Items.Select(i => i.Title).Should().Equal("Manual de geometrie", "Notite de analiza");
    }
}
