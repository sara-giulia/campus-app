using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.SearchByPhoto;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.SearchByPhoto;

public class SearchByPhotoHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid DefaultSellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ViewerId = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid AdminId = new("99999999-9999-9999-9999-999999999999");

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] GifBytes = [0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] EmptyBytes = [];

    private readonly FakeImageEmbedder _embedder = new();
    private readonly FakePhotoSemanticSearch _photoSearch = new();
    private readonly FakeClipTitleSearch _titleSearch = new();
    private readonly FakeListingRepository _listings = new();
    private readonly FakePhotoRepository _photos = new();
    private readonly FakeMemberBlockRepository _blocks = new();
    private readonly FakeMemberRepository _members = new();
    private readonly FakeListingTranslationRepository _translations = new();
    private readonly SearchByPhotoHandler _handler;

    public SearchByPhotoHandlerTests()
    {
        _handler = new SearchByPhotoHandler(
            _embedder, _photoSearch, _titleSearch, _listings, _photos, _blocks, _members, _translations, new FixedTimeProvider(Now));
    }

    private Listing AddActiveListing(string title, Guid? sellerId = null, string? description = null, Category category = Category.Textbook, decimal price = 25m)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId ?? DefaultSellerId, title, category, Condition.Good, price, Now.AddHours(-1), description)).Value;
        listing.Publish(Now.AddDays(30));
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private Member AddSuspendedMember(string name = "Ion Ionescu", string email = "ion@student.ro")
    {
        var member = Member.Create(name, email, Now.AddDays(-10)).Value;
        member.Suspend(AdminId, "spam", null, Now.AddHours(-1));
        _members.Items[member.Id] = member;
        return member;
    }

    private Photo AddCoverPhoto(Listing listing, int position = 0)
    {
        var photo = Photo.Create(listing, new ProcessedPhoto([1, 2, 3], [4, 5]), Now, position);
        _photos.Items.Add(photo);
        return photo;
    }

    [Fact]
    public async Task Given_EmptyImage_When_Handling_Then_ReturnsPhotoEmptyAndDoesNotCallEmbedderOrSearch()
    {
        var result = await _handler.HandleAsync(new SearchByPhotoQuery(EmptyBytes), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Photo.Empty");
        _embedder.CallCount.Should().Be(0);
        _photoSearch.CallCount.Should().Be(0);
        _titleSearch.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_GifImage_When_Handling_Then_ReturnsInvalidFormatAndDoesNotCallEmbedder()
    {
        var result = await _handler.HandleAsync(new SearchByPhotoQuery(GifBytes), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Photo.InvalidFormat");
        _embedder.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ImageOverTenMb_When_Handling_Then_ReturnsTooLargeAndDoesNotCallEmbedder()
    {
        var content = new byte[10_485_761];
        PngBytes.AsSpan(0, 8).CopyTo(content);

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(content), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Photo.TooLarge");
        _embedder.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_EmbedderUnavailable_When_Handling_Then_ReturnsUnavailableAndDoesNotCallSearch()
    {
        _embedder.FailWith = NoImageEmbedder.Unavailable;

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(NoImageEmbedder.Unavailable.Code);
        _embedder.CallCount.Should().Be(1);
        _photoSearch.CallCount.Should().Be(0);
        _titleSearch.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_PngImage_When_Handling_Then_PassesEmbeddingAndPageSizeToBothLanes()
    {
        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _embedder.CallCount.Should().Be(1);
        _embedder.LastImage.Should().Equal(PngBytes);

        _photoSearch.CallCount.Should().Be(1);
        _photoSearch.LastEmbedding.Should().BeSameAs(_embedder.Vector);
        _photoSearch.LastCandidates.Should().Be(SearchByPhotoQuery.Candidates);
        _photoSearch.LastMinSimilarity.Should().Be(SearchByPhotoQuery.MinSimilarity);

        _titleSearch.CallCount.Should().Be(1);
        _titleSearch.LastEmbedding.Should().BeSameAs(_embedder.Vector);
        _titleSearch.LastCandidates.Should().Be(SearchByPhotoQuery.TitleCandidates);
        _titleSearch.LastMinSimilarity.Should().Be(SearchByPhotoQuery.TitleMinSimilarity);
    }

    [Fact]
    public async Task Given_NoMatchesOnEitherLane_When_Handling_Then_ReturnsEmptyListsAndDoesNotLoadListings()
    {
        _photoSearch.Rows.Clear();
        _titleSearch.Rows.Clear();

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().BeEmpty();
        result.Value.TitleMatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_BlockedSeller_When_HandlingWithViewer_Then_FiltersOutThatListingFromBothLanes()
    {
        var listing = AddActiveListing("Algebra book");
        AddCoverPhoto(listing);
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, DefaultSellerId, 0.1));
        _titleSearch.Rows.Add(new TitleSearchCandidate(listing.Id, DefaultSellerId, 0.5));
        _blocks.Add(MemberBlock.Create(ViewerId, DefaultSellerId, Now.AddHours(-2)).Value);

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes, ViewerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().BeEmpty();
        result.Value.TitleMatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_Handling_Then_FiltersOutThatListingFromBothLanes()
    {
        var suspended = AddSuspendedMember();
        var listing = AddActiveListing("Algebra book", suspended.Id);
        AddCoverPhoto(listing);
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, suspended.Id, 0.1));
        _titleSearch.Rows.Add(new TitleSearchCandidate(listing.Id, suspended.Id, 0.3));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().BeEmpty();
        result.Value.TitleMatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoViewer_When_Handling_Then_SkipsBlocksLookupAndReturnsItem()
    {
        var listing = AddActiveListing("Algebra book");
        AddCoverPhoto(listing);
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, DefaultSellerId, 0.1));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_MultiplePhotoMatchesOfSameListing_When_Handling_Then_KeepsBestDistanceOnce()
    {
        var listing = AddActiveListing("Algebra book", price: 50m, category: Category.Textbook);
        var cover = AddCoverPhoto(listing);
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, DefaultSellerId, 0.4));
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, DefaultSellerId, 0.1));
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, DefaultSellerId, 0.3));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().ContainSingle();
        result.Value.VisualMatches[0].Id.Should().Be(listing.Id);
        result.Value.VisualMatches[0].Similarity.Should().Be(0.9);
        result.Value.VisualMatches[0].Price.Should().Be(50m);
        result.Value.VisualMatches[0].CoverPhotoId.Should().Be(cover.Id);
    }

    [Fact]
    public async Task Given_ManyListingsMatch_When_Handling_Then_SortsByDistanceAndTakesMaxResults()
    {
        for (var i = 0; i < SearchByPhotoQuery.MaxResults + 5; i++)
        {
            var l = AddActiveListing($"Listing {i:D2}");
            AddCoverPhoto(l);
            _photoSearch.Rows.Add(new PhotoSearchCandidate(l.Id, DefaultSellerId, 0.01 * (SearchByPhotoQuery.MaxResults + 5 - i)));
        }

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().HaveCount(SearchByPhotoQuery.MaxResults);
        var distances = result.Value.VisualMatches.Select(i => 1 - i.Similarity).ToList();
        distances.Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Given_RowReferencesDeletedListing_When_Handling_Then_IgnoresThatRow()
    {
        var missingId = Guid.NewGuid();
        _photoSearch.Rows.Add(new PhotoSearchCandidate(missingId, DefaultSellerId, 0.1));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().BeEmpty();
        result.Value.TitleMatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoCoverPhoto_When_Handling_Then_ReturnsItemWithoutCoverId()
    {
        var listing = AddActiveListing("Algebra book");
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, DefaultSellerId, 0.1));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().ContainSingle();
        result.Value.VisualMatches[0].CoverPhotoId.Should().BeNull();
    }

    [Fact]
    public async Task Given_EnglishLangAndFreshTranslation_When_Handling_Then_UsesTranslatedTitleOnBothLanes()
    {
        var visual = AddActiveListing("Manual de algebra", description: "liniara");
        AddCoverPhoto(visual);
        _photoSearch.Rows.Add(new PhotoSearchCandidate(visual.Id, DefaultSellerId, 0.2));
        _translations.Items.Add(ListingTranslation.Create(
            visual.Id, "en", "Algebra book", "linear",
            "ro", ListingTranslation.HashOf(visual.Title, visual.Description), Now));

        var titleOnly = AddActiveListing("Manual de chimie", description: "organica");
        AddCoverPhoto(titleOnly);
        _titleSearch.Rows.Add(new TitleSearchCandidate(titleOnly.Id, DefaultSellerId, 0.5));
        _translations.Items.Add(ListingTranslation.Create(
            titleOnly.Id, "en", "Chemistry book", "organic",
            "ro", ListingTranslation.HashOf(titleOnly.Title, titleOnly.Description), Now));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes, Lang: "en"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches[0].Title.Should().Be("Algebra book");
        result.Value.TitleMatches[0].Title.Should().Be("Chemistry book");
    }

    [Fact]
    public async Task Given_NoEnglishLang_When_Handling_Then_KeepsOriginalTitle()
    {
        var listing = AddActiveListing("Manual de algebra");
        AddCoverPhoto(listing);
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, DefaultSellerId, 0.2));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches[0].Title.Should().Be("Manual de algebra");
    }

    [Fact]
    public async Task Given_BlockedSellerButAlsoOtherListing_When_Handling_Then_OnlyFiltersBlockedOne()
    {
        var otherSellerId = Guid.NewGuid();
        var blocked = AddActiveListing("A");
        AddCoverPhoto(blocked);
        var allowed = AddActiveListing("B", otherSellerId);
        AddCoverPhoto(allowed);
        _photoSearch.Rows.Add(new PhotoSearchCandidate(blocked.Id, DefaultSellerId, 0.1));
        _photoSearch.Rows.Add(new PhotoSearchCandidate(allowed.Id, otherSellerId, 0.2));
        _blocks.Add(MemberBlock.Create(ViewerId, DefaultSellerId, Now).Value);

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes, ViewerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().ContainSingle();
        result.Value.VisualMatches[0].Id.Should().Be(allowed.Id);
    }

    [Fact]
    public async Task Given_RowAgainstMissingListingAndFilteredMatch_When_Handling_Then_ReturnsEmpty()
    {
        var suspended = AddSuspendedMember();
        var missingId = Guid.NewGuid();
        _photoSearch.Rows.Add(new PhotoSearchCandidate(missingId, suspended.Id, 0.1));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().BeEmpty();
        result.Value.TitleMatches.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OnlyTitleMatches_When_Handling_Then_ReturnsTitleListAndEmptyVisual()
    {
        var listing = AddActiveListing("Casti wireless");
        AddCoverPhoto(listing);
        _titleSearch.Rows.Add(new TitleSearchCandidate(listing.Id, DefaultSellerId, 0.5));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().BeEmpty();
        result.Value.TitleMatches.Should().ContainSingle();
        result.Value.TitleMatches[0].Id.Should().Be(listing.Id);
        result.Value.TitleMatches[0].Similarity.Should().Be(0.5);
    }

    [Fact]
    public async Task Given_ListingInBothLanes_When_Handling_Then_AppearsOnlyInVisual()
    {
        var listing = AddActiveListing("Casti wireless");
        AddCoverPhoto(listing);
        _photoSearch.Rows.Add(new PhotoSearchCandidate(listing.Id, DefaultSellerId, 0.15));
        _titleSearch.Rows.Add(new TitleSearchCandidate(listing.Id, DefaultSellerId, 0.5));

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.VisualMatches.Should().ContainSingle(x => x.Id == listing.Id);
        result.Value.TitleMatches.Should().NotContain(x => x.Id == listing.Id);
    }

    [Fact]
    public async Task Given_ManyTitleCandidates_When_Handling_Then_TakesTopTitleCandidatesOrderedByDistance()
    {
        for (var i = 0; i < SearchByPhotoQuery.TitleCandidates + 5; i++)
        {
            var l = AddActiveListing($"Listing {i:D2}");
            AddCoverPhoto(l);
            _titleSearch.Rows.Add(new TitleSearchCandidate(l.Id, DefaultSellerId, 0.01 * (SearchByPhotoQuery.TitleCandidates + 5 - i)));
        }

        var result = await _handler.HandleAsync(new SearchByPhotoQuery(PngBytes), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TitleMatches.Should().HaveCount(SearchByPhotoQuery.TitleCandidates);
        var distances = result.Value.TitleMatches.Select(i => 1 - i.Similarity).ToList();
        distances.Should().BeInAscendingOrder();
    }
}
