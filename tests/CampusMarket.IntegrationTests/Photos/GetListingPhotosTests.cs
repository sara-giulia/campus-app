using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Photos;
using CampusMarket.Api.Features.Photos.GetListingPhotos;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Photos;

public sealed class GetListingPhotosTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    // Real test images (SkiaSharp), so the processor can decode them.
    private static readonly byte[] PngImage = TestImages.Png(40, 30);
    private static readonly byte[] JpegImage = TestImages.Jpeg(40, 30);
    private static readonly byte[] WebPImage = TestImages.WebP(40, 30);

    [Fact]
    public async Task Given_ThreeUploadedPhotos_When_GettingListingPhotosWithoutToken_Then_Returns200InUploadOrder()
    {
        // Arrange
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        await SeedAsync(seller, listing);
        var first = await UploadAsSellerAsync(listing, PngImage, "image/png");
        var second = await UploadAsSellerAsync(listing, JpegImage, "image/jpeg");
        var third = await UploadAsSellerAsync(listing, WebPImage, "image/webp");
        Client.DefaultRequestHeaders.Authorization = null;

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingPhotosResponse>(Json);
        body!.Count.Should().Be(3);
        // The upload responses carry the clock's 100 ns ticks; the listing returns what PostgreSQL saved (microseconds).
        body.Items.Should().BeEquivalentTo(new[] { first, second, third }, options => options
            .WithStrictOrdering()
            .Using<DateTimeOffset>(ctx => ctx.Subject.Should().Be(ctx.Expectation.ToMicroseconds()))
            .WhenTypeIs<DateTimeOffset>());
        body.Items.Select(p => p.ContentType).Should().Equal("image/webp", "image/webp", "image/webp");
        body.Items.Should().OnlyContain(p => p.ListingId == listing.Id && p.Url == $"/api/v1/photos/{p.Id}");

        var count = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        count.Should().Be(3);
    }

    [Fact]
    public async Task Given_ListingWithoutPhotos_When_GettingListingPhotos_Then_Returns200WithEmptyItems()
    {
        // Arrange
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        await SeedAsync(seller, listing);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingPhotosResponse>(Json);
        body!.Count.Should().Be(0);
        body.Items.Should().BeEmpty();

        var count = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_PhotosOfAnotherListing_When_GettingListingPhotos_Then_TheyAreNotReturned()
    {
        // Arrange
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        var otherListing = PublishedListing(seller, "Calculator stiintific");
        await SeedAsync(seller, listing, otherListing);
        var own = await UploadAsSellerAsync(listing, PngImage, "image/png");
        await UploadAsSellerAsync(otherListing, JpegImage, "image/jpeg");
        Client.DefaultRequestHeaders.Authorization = null;

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingPhotosResponse>(Json);
        body!.Count.Should().Be(1);
        body.Items.Should().ContainSingle().Which.Id.Should().Be(own.Id);

        var count = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        count.Should().Be(2);
    }

    [Fact]
    public async Task Given_UnknownListing_When_GettingListingPhotos_Then_Returns404()
    {
        // Arrange
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        await SeedAsync(seller, listing);
        await UploadAsSellerAsync(listing, PngImage, "image/png");
        Client.DefaultRequestHeaders.Authorization = null;

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{Guid.NewGuid()}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Listing.NotFound");
        error.Status.Should().Be((int)HttpStatusCode.NotFound);

        var count = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        count.Should().Be(1);
    }

    private static Listing PublishedListing(Member seller, string title)
    {
        var listing = Listing.Create(new Listing.NewListing(seller.Id, title, Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    // Arrange: uploads a photo through the endpoint as the seller, so the file is on disk.
    private async Task<PhotoResponse> UploadAsSellerAsync(Listing listing, byte[] content, string contentType)
    {
        AuthenticateAs(listing.SellerId);
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent { { file, "file", "photo" } };

        var response = await Client.PostAsync($"/api/v1/listings/{listing.Id}/photos", form);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<PhotoResponse>(Json))!;
    }

    private static readonly Guid OtherMemberId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    // A draft listing with one photo, saved straight into the database.
    private async Task<(Listing Listing, Photo Photo)> SeedDraftWithPhotoAsync()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        var photo = Photo.Create(listing, new ProcessedPhoto([1], [1]), CreatedAt);
        await SeedAsync(seller, listing, photo);
        return (listing, photo);
    }

    [Fact]
    public async Task Given_PhotosSeededOutOfOrder_When_GettingListingPhotos_Then_ReturnsThemByPositionThenCreatedAt()
    {
        // Arrange
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        var last = Photo.Create(listing, new ProcessedPhoto([1], [1]), CreatedAt, position: 2);
        var tieNewer = Photo.Create(listing, new ProcessedPhoto([1], [1]), CreatedAt.AddHours(2), position: 1);
        var tieOlder = Photo.Create(listing, new ProcessedPhoto([1], [1]), CreatedAt.AddHours(1), position: 1);
        var cover = Photo.Create(listing, new ProcessedPhoto([1], [1]), CreatedAt.AddHours(3), position: 0);
        await SeedAsync(seller, listing, last, tieNewer, tieOlder, cover);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingPhotosResponse>(Json);
        body!.Count.Should().Be(4);
        body.Items.Select(p => p.Id).Should().Equal(cover.Id, tieOlder.Id, tieNewer.Id, last.Id);
        body.Items.Select(p => p.Position).Should().Equal(0, 1, 1, 2);

        var count = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        count.Should().Be(4);
    }

    [Fact]
    public async Task Given_DraftListing_When_SellerGetsPhotos_Then_Returns200()
    {
        // Arrange
        var (listing, photo) = await SeedDraftWithPhotoAsync();
        AuthenticateAs(listing.SellerId);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingPhotosResponse>(Json);
        body!.Items.Select(p => p.Id).Should().Equal(photo.Id);
    }

    [Fact]
    public async Task Given_DraftListing_When_AdminGetsPhotos_Then_Returns200()
    {
        // Arrange
        var (listing, photo) = await SeedDraftWithPhotoAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingPhotosResponse>(Json);
        body!.Items.Select(p => p.Id).Should().Equal(photo.Id);
    }

    [Fact]
    public async Task Given_DraftListing_When_OtherMemberGetsPhotos_Then_Returns404()
    {
        // Arrange
        var (listing, _) = await SeedDraftWithPhotoAsync();
        AuthenticateAs(OtherMemberId);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Listing.NotFound");
        error.Status.Should().Be((int)HttpStatusCode.NotFound);

        var count = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        count.Should().Be(1);
    }

    [Fact]
    public async Task Given_DraftListing_When_AnonymousGetsPhotos_Then_Returns404NotFoundNotUnauthorized()
    {
        // Arrange
        var (listing, _) = await SeedDraftWithPhotoAsync();

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/photos");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var error = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        error!.Code.Should().Be("Listing.NotFound");
        error.Status.Should().Be((int)HttpStatusCode.NotFound);

        var count = await QueryDbAsync(db => db.Set<Photo>().CountAsync());
        count.Should().Be(1);
    }
}
