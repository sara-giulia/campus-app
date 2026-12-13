using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Photos;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class GetListingOgTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private const string FrontendBaseUrl = "http://localhost:5173";
    private static readonly Guid OtherMemberId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly byte[] PngImage = TestImages.Png(40, 30);

    [Fact]
    public async Task Given_ActiveListing_When_AnonymousAsks_Then_Returns200HtmlWithOpenGraphTags()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO", description: "Carte folosita un semestru.");
        await SeedAsync(seller, listing);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        response.Content.Headers.ContentType.CharSet.Should().Be("utf-8");

        var html = await response.Content.ReadAsStringAsync();
        var canonical = $"{FrontendBaseUrl}/listings/{listing.Id}";
        html.Should().StartWith("<!DOCTYPE html>");
        html.Should().Contain("<meta property=\"og:type\" content=\"product\"");
        html.Should().Contain("<meta property=\"og:title\" content=\"Manual POO\"");
        html.Should().Contain("<meta property=\"og:description\" content=\"Carte folosita un semestru.\"");
        html.Should().Contain($"<meta property=\"og:url\" content=\"{canonical}\"");
        html.Should().Contain("<meta property=\"og:price:amount\" content=\"50\"");
        html.Should().Contain("<meta property=\"og:price:currency\" content=\"RON\"");
        html.Should().Contain("<meta name=\"twitter:card\" content=\"summary_large_image\"");
        html.Should().Contain($"<meta http-equiv=\"refresh\" content=\"0; url={canonical}\"");
        html.Should().Contain($"<link rel=\"canonical\" href=\"{canonical}\"");

        var count = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().CountAsync());
        count.Should().Be(1);
    }

    [Fact]
    public async Task Given_ListingWithPhoto_When_Handling_Then_HtmlHasOgImage()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        await SeedAsync(seller, listing);
        var cover = await UploadAsSellerAsync(listing, PngImage);
        Client.DefaultRequestHeaders.Authorization = null;

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        var ogImage = $"{FrontendBaseUrl}/api/v1/listings/{listing.Id}/og-image";
        html.Should().Contain($"<meta property=\"og:image\" content=\"{ogImage}\"");
        html.Should().Contain("<meta property=\"og:image:width\" content=\"1200\"");
        html.Should().Contain($"<meta name=\"twitter:image\" content=\"{ogImage}\"");
        cover.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Given_ListingWithoutDescription_When_Handling_Then_UsesTitleAsDescription()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Manual POO");
        await SeedAsync(seller, listing);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<meta property=\"og:description\" content=\"Manual POO\"");
    }

    [Fact]
    public async Task Given_TitleWithHtmlCharacters_When_Handling_Then_Encodes()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = PublishedListing(seller, "Laptop <Dell> & \"Co\"");
        await SeedAsync(seller, listing);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().NotContain("<Dell>");
        html.Should().Contain("&lt;Dell&gt;");
        html.Should().Contain("&amp;");
        html.Should().Contain("&quot;Co&quot;");
    }

    [Fact]
    public async Task Given_UnknownId_When_Handling_Then_Returns404WithError()
    {
        var unknownId = Guid.NewGuid();

        var response = await Client.GetAsync($"/api/v1/listings/{unknownId}/og");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Listing.NotFound");
        var count = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().CountAsync());
        count.Should().Be(0);
    }

    [Fact]
    public async Task Given_Draft_When_AnonymousAsks_Then_Returns404()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Status.Should().Be(ListingStatus.Draft);
    }

    [Fact]
    public async Task Given_Draft_When_OtherMemberAsks_Then_Returns404()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);
        AuthenticateAs(OtherMemberId);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Given_Draft_When_SellerAsks_Then_Returns200Html()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(seller.Id, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        await SeedAsync(seller, listing);
        AuthenticateAs(seller.Id);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/og");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("<meta property=\"og:title\" content=\"Manual POO\"");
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
