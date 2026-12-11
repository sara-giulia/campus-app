using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Listings.GetListingById;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Listings;

// A listing hidden by a moderator is private, like a draft (OWASP data exposure fix): its seller and an Admin
// still get 200, another member and an anonymous caller get 404 Listing.NotFound, the same answer as for a
// listing that does not exist, on every public read of a single listing.
public sealed class HiddenListingVisibilityTests : IntegrationTestBase
{
    private static readonly Guid OtherStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    // The route after /api/v1/listings/{id}: the listing itself, its photos, the OG image (a generated SVG
    // photo gives a branded JPEG), the share info, the OG page and the similar listings.
    public static TheoryData<string> Routes => new()
    {
        "",
        "/photos",
        "/og-image",
        "/share",
        "/og",
        "/similar"
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Given_HiddenListing_When_OtherMemberAsks_Then_Returns404(string route)
    {
        // Arrange
        var (seller, listing) = await SeedHiddenListingAsync();
        AuthenticateAs(OtherStudentId);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}{route}");

        // Assert
        await AssertNotFoundAsync(response, route);
        await AssertUnchangedAsync(seller, listing);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Given_HiddenListing_When_AnonymousAsks_Then_Returns404NotFoundNotUnauthorized(string route)
    {
        // Arrange: no token
        var (seller, listing) = await SeedHiddenListingAsync();

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}{route}");

        // Assert
        await AssertNotFoundAsync(response, route);
        await AssertUnchangedAsync(seller, listing);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Given_HiddenListing_When_SellerAsks_Then_Returns200(string route)
    {
        // Arrange
        var (seller, listing) = await SeedHiddenListingAsync();
        AuthenticateAs(seller.Id);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}{route}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).Should().NotBeEmpty();
        await AssertUnchangedAsync(seller, listing);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Given_HiddenListing_When_AdminAsks_Then_Returns200(string route)
    {
        // Arrange
        var (seller, listing) = await SeedHiddenListingAsync();
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}{route}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).Should().NotBeEmpty();
        await AssertUnchangedAsync(seller, listing);
    }

    [Fact]
    public async Task Given_HiddenListing_When_SellerGetsListing_Then_BodyHasHiddenStatus()
    {
        // Arrange
        var (seller, listing) = await SeedHiddenListingAsync();
        AuthenticateAs(seller.Id);

        // Act
        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<GetListingByIdResponse>(Json);
        body!.Id.Should().Be(listing.Id);
        body.Status.Should().Be(ListingStatus.Hidden);

        await AssertUnchangedAsync(seller, listing);
    }

    // A published listing of a seeded seller, with one generated SVG photo (no file needed: the OG image is
    // drawn from the title), then hidden by a moderator in the domain.
    private async Task<(Member Seller, Listing Listing)> SeedHiddenListingAsync()
    {
        var seller = Member.Create("Ion Ionescu", "ion@student.ro", CreatedAt).Value;
        var listing = Listing.Create(
            seller.Id, "Manual Analiza matematica, editia 2", Category.Textbook, Condition.Good, 40m, CreatedAt,
            "Manual pentru anul I, cu exercitii rezolvate.").Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        var photo = Photo.CreateGenerated(listing, 0, "<svg/>"u8.ToArray(), PhotoFormat.Svg, CreatedAt).Value;
        listing.Hide();
        await SeedAsync(seller, listing, photo);
        return (seller, listing);
    }

    // The photos route answers with ProblemDetails; the listing routes still answer with the Error body.
    private static async Task AssertNotFoundAsync(HttpResponseMessage response, string route)
    {
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        if (route == "/photos")
        {
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
            var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
            problem!.Code.Should().Be("Listing.NotFound");
            problem.Status.Should().Be((int)HttpStatusCode.NotFound);
            return;
        }

        var error = await response.Content.ReadFromJsonAsync<Error>(Json);
        error!.Code.Should().Be("Listing.NotFound");
        error.Type.Should().Be(ErrorType.NotFound);
    }

    // The read changed nothing: still one listing, Hidden with the same version, and its one photo.
    private async Task AssertUnchangedAsync(Member seller, Listing listing)
    {
        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync());
        saved.Id.Should().Be(listing.Id);
        saved.SellerId.Should().Be(seller.Id);
        saved.Status.Should().Be(ListingStatus.Hidden);
        saved.Version.Should().Be(listing.Version);

        var photos = await QueryDbAsync(db => db.Set<Photo>().CountAsync(p => p.ListingId == listing.Id));
        photos.Should().Be(1);
    }
}
