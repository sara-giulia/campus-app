using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Photos;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class GetListingOgImageTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private const string FrontendBaseUrl = "http://localhost:5173";

    [Fact]
    public async Task Given_ListingWithPhoto_When_AnonymousAsks_Then_Returns1200x630Jpeg()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller);
        await SeedAsync(seller, listing);
        await UploadAsSellerAsync(listing, TestImages.Png(800, 600));
        Client.DefaultRequestHeaders.Authorization = null;

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og-image");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        response.Headers.CacheControl!.Public.Should().BeTrue();
        response.Headers.CacheControl.MaxAge.Should().Be(TimeSpan.FromDays(1));

        var bytes = await response.Content.ReadAsByteArrayAsync();
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        codec.EncodedFormat.Should().Be(SKEncodedImageFormat.Jpeg);
        codec.Info.Width.Should().Be(1200);
        codec.Info.Height.Should().Be(630);

        var photos = await QueryDbAsync(db => db.Set<Photo>().AsNoTracking().CountAsync());
        photos.Should().Be(1);
    }

    [Fact]
    public async Task Given_ListingWithPhoto_When_AskedWithHead_Then_Returns200JpegWithoutBody()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller);
        await SeedAsync(seller, listing);
        await UploadAsSellerAsync(listing, TestImages.Png(200, 100));
        Client.DefaultRequestHeaders.Authorization = null;

        using var request = new HttpRequestMessage(HttpMethod.Head, $"/api/v1/listings/{listing.Id}/og-image");
        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        (await response.Content.ReadAsByteArrayAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OnlyAGeneratedSvg_When_Asking_Then_ReturnsBrandedJpegAndTheOgPageUsesTheOgImage()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller);
        var svg = Photo.CreateGenerated(listing, 0, "<svg/>"u8.ToArray(), PhotoFormat.Svg, CreatedAt).Value;
        await SeedAsync(seller, listing, svg);

        var image = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og-image");
        var og = await Client.GetStringAsync($"/api/v1/listings/{listing.Id}/og");

        image.StatusCode.Should().Be(HttpStatusCode.OK);
        image.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        og.Should().Contain($"<meta property=\"og:image\" content=\"{FrontendBaseUrl}/api/v1/listings/{listing.Id}/og-image\"");
    }

    [Fact]
    public async Task Given_NoPhotos_When_AskingOgPage_Then_UsesTheDefaultImage()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller);
        await SeedAsync(seller, listing);

        var og = await Client.GetStringAsync($"/api/v1/listings/{listing.Id}/og");

        og.Should().Contain($"<meta property=\"og:image\" content=\"{FrontendBaseUrl}/og-default.png\"");
    }

    [Fact]
    public async Task Given_Draft_When_AnonymousAsks_Then_Returns404()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);
        await UploadAsSellerAsync(listing, TestImages.Png(200, 100));
        Client.DefaultRequestHeaders.Authorization = null;

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og-image");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Given_UnknownListing_When_Asking_Then_Returns404()
    {
        var response = await Client.GetAsync($"/api/v1/listings/{Guid.NewGuid()}/og-image");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Given_ActiveListing_When_OgPageAskedWithHead_Then_Returns200Html()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller);
        await SeedAsync(seller, listing);

        using var request = new HttpRequestMessage(HttpMethod.Head, $"/api/v1/listings/{listing.Id}/og");
        var response = await Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
    }

    private static Listing PublishedListing(Member seller)
    {
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    private async Task UploadAsSellerAsync(Listing listing, byte[] content)
    {
        AuthenticateAs(listing.SellerId);
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { file, "file", "photo" } };

        var response = await Client.PostAsync($"/api/v1/listings/{listing.Id}/photos", form);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadFromJsonAsync<PhotoResponse>(Json)).Should().NotBeNull();
    }
}
