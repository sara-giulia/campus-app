using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Listings.GetListingShare;
using CampusMarket.Api.Features.Photos;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class GetListingShareTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private const string FrontendBaseUrl = "http://localhost:5173";
    private static readonly Guid OtherMemberId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly byte[] PngImage = TestImages.Png(40, 30);

    [Fact]
    public async Task Given_ActiveListing_When_AnonymousAsks_Then_Returns200WithShareInfo()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO", description: "Carte folosita un semestru.");
        await SeedAsync(seller, listing);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/share");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingShareResponse>(Json);
        body.Should().Be(new GetListingShareResponse(
            listing.Id,
            "Manual POO",
            50m,
            $"{FrontendBaseUrl}/listings/{listing.Id}",
            $"{FrontendBaseUrl}/api/v1/listings/{listing.Id}/og",
            $"{FrontendBaseUrl}/og-default.png",
            "Carte folosita un semestru."));

        var count = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().CountAsync());
        count.Should().Be(1);
    }

    [Fact]
    public async Task Given_ActiveListingWithPhoto_When_Handling_Then_ReturnsOgImageUrl()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        await SeedAsync(seller, listing);
        var cover = await UploadAsSellerAsync(listing, PngImage);
        Client.DefaultRequestHeaders.Authorization = null;

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/share");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetListingShareResponse>(Json);
        body!.ImageUrl.Should().Be($"{FrontendBaseUrl}/api/v1/listings/{listing.Id}/og-image");
        body.CanonicalUrl.Should().Be($"{FrontendBaseUrl}/listings/{listing.Id}");
        body.OgUrl.Should().Be($"{FrontendBaseUrl}/api/v1/listings/{listing.Id}/og");

        var count = await QueryDbAsync(db => db.Set<Photo>().AsNoTracking().CountAsync());
        count.Should().Be(1);
    }

    [Fact]
    public async Task Given_UnknownId_When_Handling_Then_Returns404()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        await SeedAsync(seller, listing);
        var unknownId = Guid.NewGuid();

        var response = await Client.GetAsync($"/api/v1/listings/{unknownId}/share");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotFound");
        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(listing.Id);
    }

    [Fact]
    public async Task Given_Draft_When_AnonymousAsks_Then_Returns404()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/share");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotFound");

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Draft);
    }

    [Fact]
    public async Task Given_Draft_When_SellerAsks_Then_Returns200()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);
        AuthenticateAs(seller.Id);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/share");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetListingShareResponse>(Json);
        body!.Id.Should().Be(listing.Id);
        body.CanonicalUrl.Should().Be($"{FrontendBaseUrl}/listings/{listing.Id}");
    }

    [Fact]
    public async Task Given_Draft_When_AdminAsks_Then_Returns200()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);
        AuthenticateAs(AdminId, "Admin");

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/share");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetListingShareResponse>(Json);
        body!.Id.Should().Be(listing.Id);
    }

    [Fact]
    public async Task Given_Draft_When_OtherMemberAsks_Then_Returns404()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);
        AuthenticateAs(OtherMemberId);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/share");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotFound");
    }

    [Fact]
    public async Task Given_SuspendedSeller_When_AnonymousAsks_Then_Returns404()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        seller.Suspend(AdminId, "Scam", null, DateTimeOffset.UtcNow.AddMinutes(-5));
        await SeedAsync(seller, listing);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/share");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotFound");
    }

    private static Listing PublishedListing(Member seller, string title, string? description = null)
    {
        var listing = Listing.Create(new Listing.NewListing(seller.Id, title, Category.Textbook, Condition.Good, 50m, CreatedAt, description)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    private async Task<PhotoResponse> UploadAsSellerAsync(Listing listing, byte[] content)
    {
        AuthenticateAs(listing.SellerId);
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { file, "file", "photo" } };

        var response = await Client.PostAsync($"/api/v1/listings/{listing.Id}/photos", form);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<PhotoResponse>(Json))!;
    }
}
