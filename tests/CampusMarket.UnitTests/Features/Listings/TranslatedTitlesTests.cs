using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings;

public class TranslatedTitlesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = Guid.NewGuid();

    private readonly FakeListingTranslationRepository _translations = new();

    private static Listing Active(string title, string? description = "Stare buna") =>
        Listing.Create(new Listing.NewListing(SellerId, title, Category.Textbook, Condition.Good, 30m, Now, description)).Value;

    private void Store(Listing listing, string title, string source = "ro", string? hash = null) =>
        _translations.Items.Add(ListingTranslation.Create(
            listing.Id, "en", title, null, source, hash ?? ListingTranslation.HashOf(listing.Title, listing.Description), Now));

    [Theory]
    [InlineData(null)]
    [InlineData("ro")]
    [InlineData("xx")]
    public async Task Given_LanguageThatIsNotEnglish_When_Getting_Then_EmptyAndRepositoryNotCalled(string? lang)
    {
        var listing = Active("Manual");
        Store(listing, "Book");
        var repository = new CountingTranslationRepository(_translations);

        var titles = await TranslatedTitles.EnglishAsync(repository, lang, [listing], CancellationToken.None);

        titles.Should().BeEmpty();
        repository.GetManyCalls.Should().Be(0);
    }

    [Fact]
    public async Task Given_EmptyPage_When_Getting_Then_EmptyAndRepositoryNotCalled()
    {
        var repository = new CountingTranslationRepository(_translations);

        var titles = await TranslatedTitles.EnglishAsync(repository, "en", [], CancellationToken.None);

        titles.Should().BeEmpty();
        repository.GetManyCalls.Should().Be(0);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("EN")]
    public async Task Given_FreshRow_When_Getting_Then_ReturnsEnglishTitle(string lang)
    {
        var listing = Active("Manual");
        Store(listing, "Book");

        var titles = await TranslatedTitles.EnglishAsync(_translations, lang, [listing], CancellationToken.None);

        titles.Should().Equal(new Dictionary<Guid, string> { [listing.Id] = "Book" });
    }

    [Fact]
    public async Task Given_StaleOriginalOrMissingRows_When_Getting_Then_LeftOut()
    {
        var stale = Active("Manual");
        Store(stale, "Old book", hash: "other-hash");
        var original = Active("Notes");
        Store(original, "Notes", source: "en");
        var missing = Active("Calculator");

        var titles = await TranslatedTitles.EnglishAsync(_translations, "en", [stale, original, missing], CancellationToken.None);

        titles.Should().BeEmpty();
    }

    private sealed class CountingTranslationRepository(FakeListingTranslationRepository inner) : IListingTranslationRepository
    {
        public int GetManyCalls { get; private set; }

        public Task<ListingTranslation?> GetAsync(Guid listingId, string targetLanguage, CancellationToken ct = default) =>
            inner.GetAsync(listingId, targetLanguage, ct);

        public Task<IReadOnlyList<ListingTranslation>> GetManyAsync(
            IReadOnlyCollection<Guid> listingIds, string targetLanguage, CancellationToken ct = default)
        {
            GetManyCalls++;
            return inner.GetManyAsync(listingIds, targetLanguage, ct);
        }

        public Task SaveAsync(ListingTranslation translation, CancellationToken ct = default) =>
            inner.SaveAsync(translation, ct);
    }
}
