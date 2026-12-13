using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Listings.GetListingDuplicates;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Listings.GetListingDuplicates;

public class GetListingDuplicatesHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ExpiresAt = Now.AddDays(30);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherSellerId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid BuyerId = new("33333333-3333-3333-3333-333333333333");
    private const string DraftTitle = "Laptop Dell Latitude 5490";
    private const string DraftDescription = "Procesor i5, 8GB RAM.";
    private const double Threshold = 0.88;

    // The draft points along the first axis; a candidate with similarity s gets (s, sqrt(1 - s²)),
    // a vector of length 1 whose dot product with the draft is exactly s.
    private static readonly double[] DraftVector = [1, 0];

    private static double[] VectorWithSimilarity(double similarity) => [similarity, Math.Sqrt(1 - similarity * similarity)];

    private static Listing BuildDraft(Guid? sellerId = null, string title = DraftTitle) =>
        Listing.Create(new Listing.NewListing(sellerId ?? SellerId, title, Category.Electronics, Condition.Good, 1500m, Now, DraftDescription)).Value;

    private static Listing BuildListing(
        ListingStatus status,
        string title,
        DateTimeOffset createdAt,
        Guid? sellerId = null,
        decimal price = 1400m,
        string? description = "Merge perfect.")
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId ?? SellerId, title, Category.Electronics, Condition.Good, price, createdAt, description)).Value;
        if (status == ListingStatus.Draft)
            return listing;

        listing.Publish(ExpiresAt);
        _ = status switch
        {
            ListingStatus.Reserved => listing.Reserve(BuyerId, Now).IsSuccess,
            ListingStatus.Sold => listing.ConfirmSale(listing.Reserve(BuyerId, Now).Value.Id, Now).IsSuccess,
            ListingStatus.Hidden => listing.Hide().IsSuccess,
            ListingStatus.Expired => listing.Expire(ExpiresAt),
            _ => true
        };
        return listing;
    }

    private static FakeListingRepository Seed(params Listing[] listings)
    {
        var repository = new FakeListingRepository();
        foreach (var listing in listings)
            repository.Items[listing.Id] = listing;
        return repository;
    }

    private static FakeDuplicateListingFinder FinderWithDraftVector()
    {
        var finder = new FakeDuplicateListingFinder();
        finder.Vectors[DraftTitle] = DraftVector;
        return finder;
    }

    private static GetListingDuplicatesHandler BuildHandler(
        FakeListingRepository repository, FakeDuplicateListingFinder finder, double threshold = Threshold) =>
        new(repository, finder, Options.Create(new DuplicateListingOptions { Threshold = threshold }));

    [Fact]
    public async Task Given_UnknownId_When_Handling_Then_ReturnsNotFoundAndDoesNotCallFinder()
    {
        var repository = new FakeListingRepository();
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);
        var id = Guid.NewGuid();

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{id}' was not found.");
        finder.CallCount.Should().Be(0);
        repository.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DraftOfAnotherSeller_When_Handling_Then_ReturnsForbiddenNotOwnerAndDoesNotCallFinder()
    {
        var draft = BuildDraft();
        var repository = Seed(draft);
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, OtherSellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller can check this listing for duplicates.");
        finder.CallCount.Should().Be(0);
        repository.Items.Should().ContainSingle();
        repository.UpdateCount.Should().Be(0);
    }

    [Theory]
    [InlineData(ListingStatus.Active)]
    [InlineData(ListingStatus.Reserved)]
    [InlineData(ListingStatus.Sold)]
    [InlineData(ListingStatus.Hidden)]
    [InlineData(ListingStatus.Expired)]
    public async Task Given_ListingThatIsNotADraft_When_SellerChecks_Then_ReturnsNotDraftAndDoesNotCallFinder(ListingStatus status)
    {
        var listing = BuildListing(status, DraftTitle, Now);
        var repository = Seed(listing);
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(listing.Id, SellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Listing.NotDraft");
        result.Error.Message.Should().Be("Only a draft listing can be checked for duplicates.");
        finder.CallCount.Should().Be(0);
        listing.Status.Should().Be(status);
    }

    [Fact]
    public async Task Given_ActiveListingOfAnotherSeller_When_Checking_Then_ReturnsNotOwnerBeforeNotDraft()
    {
        var listing = BuildListing(ListingStatus.Active, DraftTitle, Now);
        var repository = Seed(listing);
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(listing.Id, OtherSellerId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller can check this listing for duplicates.");
    }

    [Fact]
    public async Task Given_SellerWithNoOtherListings_When_Checking_Then_ReturnsCheckedWithNoItems()
    {
        var draft = BuildDraft();
        var repository = Seed(draft);
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Checked.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        finder.CallCount.Should().Be(1);
        finder.LastCandidates.Should().BeEmpty();
        repository.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_Draft_When_Checking_Then_FinderGetsTheDraftTitleAndDescription()
    {
        var draft = BuildDraft();
        var repository = Seed(draft);
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);

        await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        finder.LastDraft.Should().Be(new DuplicateText(DraftTitle, DraftDescription));
    }

    [Fact]
    public async Task Given_NearDuplicateAboveThreshold_When_Checking_Then_ReturnsItWithEveryField()
    {
        var draft = BuildDraft();
        var old = BuildListing(ListingStatus.Active, "LAPTOP DELL LATITUDE 5940", Now.AddDays(-3), price: 1350m);
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = VectorWithSimilarity(0.93);
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Checked.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Id.Should().Be(old.Id);
        item.Title.Should().Be("LAPTOP DELL LATITUDE 5940");
        item.Status.Should().Be(ListingStatus.Active);
        item.Price.Should().Be(1350m);
        item.CreatedAt.Should().Be(Now.AddDays(-3));
        item.ExpiresAt.Should().Be(ExpiresAt);
        item.Similarity.Should().Be(0.93);
        finder.LastCandidates.Should().Equal(new DuplicateCandidate(old.Id, old.Title, "Merge perfect."));
        repository.Items.Should().HaveCount(2);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_SimilarityExactlyAtThreshold_When_Checking_Then_ReturnsTheListing()
    {
        var draft = BuildDraft();
        var old = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1));
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = VectorWithSimilarity(Threshold);
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Similarity.Should().Be(0.88);
    }

    [Fact]
    public async Task Given_SimilarityJustBelowThreshold_When_Checking_Then_ReturnsNoItems()
    {
        var draft = BuildDraft();
        var old = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1));
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = VectorWithSimilarity(0.8799);
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Checked.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        finder.LastCandidates.Should().ContainSingle().Which.ListingId.Should().Be(old.Id);
    }

    [Theory]
    [InlineData(ListingStatus.Active)]
    [InlineData(ListingStatus.Reserved)]
    [InlineData(ListingStatus.Expired)]
    public async Task Given_IdenticalListingWithCountedStatus_When_Checking_Then_ReturnsItWithItsStatus(ListingStatus status)
    {
        var draft = BuildDraft();
        var old = BuildListing(status, "Laptop Dell", Now.AddDays(-1));
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = DraftVector;
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Id.Should().Be(old.Id);
        item.Status.Should().Be(status);
        item.Similarity.Should().Be(1);
    }

    [Theory]
    [InlineData(ListingStatus.Draft)]
    [InlineData(ListingStatus.Sold)]
    [InlineData(ListingStatus.Hidden)]
    public async Task Given_IdenticalListingWithStatusThatDoesNotCount_When_Checking_Then_ItIsNeitherACandidateNorReturned(ListingStatus status)
    {
        var draft = BuildDraft();
        var old = BuildListing(status, "Laptop Dell", Now.AddDays(-1));
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = DraftVector;
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        finder.LastCandidates.Should().BeEmpty();
        old.Status.Should().Be(status);
    }

    [Fact]
    public async Task Given_IdenticalActiveListingOfAnotherSeller_When_Checking_Then_ItIsNeitherACandidateNorReturned()
    {
        var draft = BuildDraft();
        var other = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1), sellerId: OtherSellerId);
        var repository = Seed(draft, other);
        var finder = FinderWithDraftVector();
        finder.Vectors[other.Title] = DraftVector;
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        finder.LastCandidates.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_FourNearDuplicates_When_Checking_Then_ReturnsTheThreeClosestHighestFirst()
    {
        var draft = BuildDraft();
        var a = BuildListing(ListingStatus.Active, "A", Now.AddDays(-4));
        var b = BuildListing(ListingStatus.Active, "B", Now.AddDays(-3));
        var c = BuildListing(ListingStatus.Active, "C", Now.AddDays(-2));
        var d = BuildListing(ListingStatus.Active, "D", Now.AddDays(-1));
        var repository = Seed(draft, a, b, c, d);
        var finder = FinderWithDraftVector();
        finder.Vectors["A"] = VectorWithSimilarity(0.95);
        finder.Vectors["B"] = VectorWithSimilarity(0.99);
        finder.Vectors["C"] = VectorWithSimilarity(0.90);
        finder.Vectors["D"] = VectorWithSimilarity(0.92);
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(b.Id, a.Id, d.Id);
        result.Value.Items.Select(i => i.Similarity).Should().Equal(0.99, 0.95, 0.92);
        GetListingDuplicatesQuery.MaxResults.Should().Be(3);
    }

    [Fact]
    public async Task Given_TwoListingsWithTheSameSimilarity_When_Checking_Then_TheNewerComesFirst()
    {
        var draft = BuildDraft();
        var older = BuildListing(ListingStatus.Active, "Older", Now.AddDays(-5));
        var newer = BuildListing(ListingStatus.Active, "Newer", Now.AddDays(-1));
        var repository = Seed(draft, older, newer);
        var finder = FinderWithDraftVector();
        finder.Vectors["Older"] = VectorWithSimilarity(0.9);
        finder.Vectors["Newer"] = VectorWithSimilarity(0.9);
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(newer.Id, older.Id);
    }

    [Fact]
    public async Task Given_TwoListingsWithTheSameSimilarityAndCreatedAt_When_Checking_Then_TheyAreOrderedById()
    {
        var draft = BuildDraft();
        var first = BuildListing(ListingStatus.Active, "First", Now.AddDays(-1));
        var second = BuildListing(ListingStatus.Active, "Second", Now.AddDays(-1));
        var repository = Seed(draft, first, second);
        var finder = FinderWithDraftVector();
        finder.Vectors["First"] = VectorWithSimilarity(0.9);
        finder.Vectors["Second"] = VectorWithSimilarity(0.9);
        var handler = BuildHandler(repository, finder);
        var expected = new[] { first.Id, second.Id }.Order().ToList();

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).Should().Equal(expected);
    }

    // The real finder computes at most DuplicateListingFinder.MaxComputed (10) missing vectors, in the
    // order of the candidates, so the handler gives the newest listings first.
    [Fact]
    public async Task Given_CandidatesSeededOldestFirst_When_Checking_Then_FinderGetsThemNewestFirst()
    {
        var draft = BuildDraft();
        var oldest = BuildListing(ListingStatus.Expired, "Oldest", Now.AddDays(-9));
        var middle = BuildListing(ListingStatus.Reserved, "Middle", Now.AddDays(-5));
        var newest = BuildListing(ListingStatus.Active, "Newest", Now.AddDays(-1));
        var repository = Seed(oldest, middle, draft, newest);
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);

        await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        finder.LastCandidates.Select(c => c.ListingId).Should().Equal(newest.Id, middle.Id, oldest.Id);
    }

    [Fact]
    public async Task Given_CandidatesWithTheSameCreatedAt_When_Checking_Then_FinderGetsThemOrderedById()
    {
        var draft = BuildDraft();
        var first = BuildListing(ListingStatus.Active, "First", Now.AddDays(-1));
        var second = BuildListing(ListingStatus.Active, "Second", Now.AddDays(-1));
        var third = BuildListing(ListingStatus.Active, "Third", Now.AddDays(-1));
        var repository = Seed(draft, first, second, third);
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);

        await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        finder.LastCandidates.Should().HaveCount(3);
        finder.LastCandidates.Should().BeInAscendingOrder(c => c.ListingId);
    }

    [Fact]
    public async Task Given_CandidateWithoutDescription_When_Checking_Then_FinderGetsANullDescription()
    {
        var draft = BuildDraft();
        var old = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1), description: null);
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        var handler = BuildHandler(repository, finder);

        await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        finder.LastCandidates.Should().Equal(new DuplicateCandidate(old.Id, "Laptop Dell", null));
    }

    [Fact]
    public async Task Given_ModelOffOrFailed_When_Checking_Then_ReturnsNotCheckedWithNoItems()
    {
        var draft = BuildDraft();
        var old = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1));
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = DraftVector;
        finder.Checked = false;
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Checked.Should().BeFalse();
        result.Value.Items.Should().BeEmpty();
        finder.CallCount.Should().Be(1);
        repository.Items.Should().HaveCount(2);
        repository.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_MatchForAListingThatIsNotACandidate_When_Checking_Then_ItIsIgnored()
    {
        var draft = BuildDraft();
        var other = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1), sellerId: OtherSellerId);
        var repository = Seed(draft, other);
        var finder = FinderWithDraftVector();
        finder.ExtraMatches.Add(new SemanticMatch(other.Id, 0.99));
        finder.ExtraMatches.Add(new SemanticMatch(Guid.NewGuid(), 0.99));
        var handler = BuildHandler(repository, finder);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Checked.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_HigherThresholdInOptions_When_Checking_Then_ASimilarityUnderItIsNotReturned()
    {
        var draft = BuildDraft();
        var old = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1));
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = VectorWithSimilarity(0.93);
        var handler = BuildHandler(repository, finder, threshold: 0.95);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_LowerThresholdInOptions_When_Checking_Then_ASimilarityUnderTheDefaultIsReturned()
    {
        var draft = BuildDraft();
        var old = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1));
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = VectorWithSimilarity(0.6);
        var handler = BuildHandler(repository, finder, threshold: 0.5);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Similarity.Should().Be(0.6);
    }

    [Fact]
    public async Task Given_SimilarityAtAMidpoint_When_Checking_Then_ItIsRoundedAwayFromZeroToTwoDecimals()
    {
        var draft = BuildDraft();
        var old = BuildListing(ListingStatus.Active, "Laptop Dell", Now.AddDays(-1));
        var repository = Seed(draft, old);
        var finder = FinderWithDraftVector();
        finder.Vectors[old.Title] = VectorWithSimilarity(0.625);
        var handler = BuildHandler(repository, finder, threshold: 0.5);

        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(draft.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Similarity.Should().Be(0.63);
    }
}
