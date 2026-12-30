using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Listings.GetListingOgImage;
using CampusMarket.Api.Features.Listings.GetListingShare;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Listings.GetListingShare;

public class GetListingShareHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherMemberId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private const string BaseUrl = "https://campus.example";

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] ThumbnailBytes = [9, 9];

    private static Listing BuildListing(bool publish = true, string? description = null)
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now, description)).Value;
        if (publish)
            listing.Publish(Now.AddDays(30));
        return listing;
    }

    private static Photo BuildPhoto(Listing listing, DateTimeOffset createdAt, int position = 0) =>
        Photo.Create(listing, new ProcessedPhoto(PngBytes, ThumbnailBytes), createdAt, position);

    private static GetListingShareHandler BuildHandler(
        FakeListingRepository listings,
        FakePhotoRepository photos,
        FakeMemberRepository members,
        string baseUrl = BaseUrl) =>
        new(
            listings,
            photos,
            members,
            Options.Create(new FrontendOptions { BaseUrl = baseUrl }),
            new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_ActiveListingWithPhotos_When_AnonymousAsks_Then_ReturnsShareInfoWithCoverImage()
    {
        var listing = BuildListing(description: "Clean copy, no highlights.");
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var cover = BuildPhoto(listing, Now, position: 0);
        var second = BuildPhoto(listing, Now.AddHours(1), position: 1);
        var photos = new FakePhotoRepository();
        photos.Items.AddRange([second, cover]);
        var before = photos.Items.ToList();
        var handler = BuildHandler(listings, photos, new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(listing.Id);
        result.Value.Title.Should().Be("Algebra book");
        result.Value.Price.Should().Be(25m);
        result.Value.CanonicalUrl.Should().Be($"{BaseUrl}/listings/{listing.Id}");
        result.Value.OgUrl.Should().Be($"{BaseUrl}/api/v1/listings/{listing.Id}/og");
        GetListingOgImageHandler.ShareCover(photos.Items)!.Id.Should().Be(cover.Id);
        result.Value.ImageUrl.Should().Be($"{BaseUrl}/api/v1/listings/{listing.Id}/og-image");
        result.Value.Description.Should().Be("Clean copy, no highlights.");
        photos.Items.Should().Equal(before);
    }

    [Fact]
    public async Task Given_ListingWithoutPhotos_When_Handling_Then_ReturnsDefaultImageUrl()
    {
        var listing = BuildListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var handler = BuildHandler(listings, new FakePhotoRepository(), new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ImageUrl.Should().Be($"{BaseUrl}/og-default.png");
        result.Value.Description.Should().BeNull();
    }

    [Fact]
    public async Task Given_PhotosWithDifferentPositions_When_Handling_Then_PicksLowestPositionAsCover()
    {
        var listing = BuildListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var second = BuildPhoto(listing, Now, position: 2);
        var cover = BuildPhoto(listing, Now, position: 0);
        var third = BuildPhoto(listing, Now, position: 1);
        var photos = new FakePhotoRepository();
        photos.Items.AddRange([second, third, cover]);
        var handler = BuildHandler(listings, photos, new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        GetListingOgImageHandler.ShareCover(photos.Items)!.Id.Should().Be(cover.Id);
        result.Value.ImageUrl.Should().Be($"{BaseUrl}/api/v1/listings/{listing.Id}/og-image");
    }

    [Fact]
    public async Task Given_PhotosWithSamePosition_When_Handling_Then_PicksEarliestCreatedAt()
    {
        var listing = BuildListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var newer = BuildPhoto(listing, Now.AddHours(1), position: 0);
        var oldest = BuildPhoto(listing, Now, position: 0);
        var photos = new FakePhotoRepository();
        photos.Items.AddRange([newer, oldest]);
        var handler = BuildHandler(listings, photos, new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        GetListingOgImageHandler.ShareCover(photos.Items)!.Id.Should().Be(oldest.Id);
        result.Value.ImageUrl.Should().Be($"{BaseUrl}/api/v1/listings/{listing.Id}/og-image");
    }

    [Fact]
    public async Task Given_PhotosWithSamePositionAndCreatedAt_When_Handling_Then_PicksSmallestId()
    {
        var listing = BuildListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var first = BuildPhoto(listing, Now, position: 0);
        var second = BuildPhoto(listing, Now, position: 0);
        var photos = new FakePhotoRepository();
        photos.Items.AddRange([first, second]);
        var handler = BuildHandler(listings, photos, new FakeMemberRepository());

        var expectedId = new[] { first.Id, second.Id }.OrderBy(id => id).First();
        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        GetListingOgImageHandler.ShareCover(photos.Items)!.Id.Should().Be(expectedId);
        result.Value.ImageUrl.Should().Be($"{BaseUrl}/api/v1/listings/{listing.Id}/og-image");
    }

    [Fact]
    public async Task Given_BaseUrlWithTrailingSlash_When_Handling_Then_DoesNotDoubleSlash()
    {
        var listing = BuildListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var cover = BuildPhoto(listing, Now);
        var photos = new FakePhotoRepository();
        photos.Items.Add(cover);
        var handler = BuildHandler(listings, photos, new FakeMemberRepository(), baseUrl: $"{BaseUrl}/");

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        result.Value.CanonicalUrl.Should().Be($"{BaseUrl}/listings/{listing.Id}");
        result.Value.OgUrl.Should().Be($"{BaseUrl}/api/v1/listings/{listing.Id}/og");
        GetListingOgImageHandler.ShareCover(photos.Items)!.Id.Should().Be(cover.Id);
        result.Value.ImageUrl.Should().Be($"{BaseUrl}/api/v1/listings/{listing.Id}/og-image");
    }

    [Fact]
    public async Task Given_UnknownListing_When_Handling_Then_ReturnsNotFound()
    {
        var listings = new FakeListingRepository();
        var unknownId = Guid.NewGuid();
        var handler = BuildHandler(listings, new FakePhotoRepository(), new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(unknownId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{unknownId}' was not found.");
    }

    [Fact]
    public async Task Given_Draft_When_AnonymousAsks_Then_ReturnsNotFound()
    {
        var listing = BuildListing(publish: false);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var handler = BuildHandler(listings, new FakePhotoRepository(), new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{listing.Id}' was not found.");
    }

    [Fact]
    public async Task Given_Draft_When_OtherMemberAsks_Then_ReturnsNotFound()
    {
        var listing = BuildListing(publish: false);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var handler = BuildHandler(listings, new FakePhotoRepository(), new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id, OtherMemberId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotFound");
    }

    [Fact]
    public async Task Given_Draft_When_SellerAsks_Then_ReturnsShareInfo()
    {
        var listing = BuildListing(publish: false);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var handler = BuildHandler(listings, new FakePhotoRepository(), new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(listing.Id);
        result.Value.CanonicalUrl.Should().Be($"{BaseUrl}/listings/{listing.Id}");
    }

    [Fact]
    public async Task Given_DraftWithoutPrice_When_SellerAsks_Then_ReturnsNullPrice()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, null, Now)).Value;
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var handler = BuildHandler(listings, new FakePhotoRepository(), new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id, SellerId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Price.Should().BeNull();
    }

    [Fact]
    public async Task Given_Draft_When_AdminAsks_Then_ReturnsShareInfo()
    {
        var listing = BuildListing(publish: false);
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var handler = BuildHandler(listings, new FakePhotoRepository(), new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id, AdminId, IsAdmin: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(listing.Id);
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_AnonymousAsks_Then_ReturnsNotFound()
    {
        var seller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
        seller.Suspend(AdminId, "Scam", Now.AddDays(1), Now);
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var handler = BuildHandler(listings, new FakePhotoRepository(), members);

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Listing.NotFound");
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_AdminAsks_Then_ReturnsShareInfo()
    {
        var seller = Member.Create("Ion Ionescu", "ion@campus.ro", Now).Value;
        seller.Suspend(AdminId, "Scam", Now.AddDays(1), Now);
        var members = new FakeMemberRepository();
        members.Items[seller.Id] = seller;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var handler = BuildHandler(listings, new FakePhotoRepository(), members);

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id, AdminId, IsAdmin: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(listing.Id);
    }

    [Fact]
    public async Task Given_PhotosOfAnotherListing_When_Handling_Then_IgnoresThem()
    {
        var listing = BuildListing();
        var otherListing = Listing.Create(new Listing.NewListing(SellerId, "Physics notes", Category.Textbook, Condition.Good, 10m, Now)).Value;
        otherListing.Publish(Now.AddDays(30));
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        listings.Items[otherListing.Id] = otherListing;
        var strangerPhoto = BuildPhoto(otherListing, Now);
        var photos = new FakePhotoRepository();
        photos.Items.Add(strangerPhoto);
        var handler = BuildHandler(listings, photos, new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        result.Value.ImageUrl.Should().Be($"{BaseUrl}/og-default.png");
    }

    [Fact]
    public async Task Given_OnlyAGeneratedSvg_When_Handling_Then_PointsAtTheOgImageEndpointForTheBrandedFallback()
    {
        var listing = BuildListing();
        var listings = new FakeListingRepository();
        listings.Items[listing.Id] = listing;
        var svg = Photo.CreateGenerated(listing, 0, "<svg/>"u8.ToArray(), PhotoFormat.Svg, Now).Value;
        var photos = new FakePhotoRepository();
        photos.Items.Add(svg);
        var handler = BuildHandler(listings, photos, new FakeMemberRepository());

        var result = await handler.HandleAsync(new GetListingShareQuery(listing.Id), CancellationToken.None);

        result.Value.ImageUrl.Should().Be($"{BaseUrl}/api/v1/listings/{listing.Id}/og-image");
    }

    [Fact]
    public void Given_SvgBeforeARealPhoto_When_PickingTheShareCover_Then_SkipsTheSvg()
    {
        var listing = BuildListing();
        var svg = Photo.CreateGenerated(listing, 0, "<svg/>"u8.ToArray(), PhotoFormat.Svg, Now).Value;
        var real = BuildPhoto(listing, Now.AddHours(1), position: 1);

        GetListingOgImageHandler.ShareCover([svg, real]).Should().BeSameAs(real);
    }
}
