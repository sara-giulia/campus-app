using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Listings.GetListings;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class GetListingsVerifiedSellerTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static Listing PublishedListing(Guid sellerId, string title) =>
        PublishedListing(sellerId, title, CreatedAt);

    private static Listing PublishedListing(Guid sellerId, string title, DateTimeOffset createdAt)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, Category.Textbook, Condition.Good, 25m, createdAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    [Fact]
    public async Task Given_VerifiedAndRegularSellers_When_GettingListings_Then_EachItemCarriesTheSellerBadge()
    {
        var verified = Member.Create("Verificat", "ana@info.uaic.ro", CreatedAt).Value;
        var regular = Member.Create("Regular", "dan@yahoo.com", CreatedAt).Value;
        var fromVerified = PublishedListing(verified.Id, "Carte verificata");
        var fromRegular = PublishedListing(regular.Id, "Carte regular", CreatedAt.AddHours(1));
        await SeedAsync(verified, regular, fromVerified, fromRegular);

        var response = await Client.GetAsync("/api/v1/listings");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json))!;
        body.Items.Should().HaveCount(2);
        body.Items.Single(i => i.Id == fromVerified.Id).SellerStudentVerified.Should().BeTrue();
        body.Items.Single(i => i.Id == fromRegular.Id).SellerStudentVerified.Should().BeFalse();
    }

    [Fact]
    public async Task Given_VerifiedSellerOnlyTrue_When_GettingListings_Then_ReturnsOnlyVerifiedSellersListings()
    {
        var verified = Member.Create("Verificat", "ana@info.uaic.ro", CreatedAt).Value;
        var admin = Member.Register("Admin", "admin@yahoo.com", "hashed", CreatedAt, MemberRole.Admin).Value;
        var regular = Member.Create("Regular", "dan@yahoo.com", CreatedAt).Value;
        var fromVerified = PublishedListing(verified.Id, "Carte verificata");
        var fromAdmin = PublishedListing(admin.Id, "Carte admin", CreatedAt.AddHours(1));
        var fromRegular = PublishedListing(regular.Id, "Carte regular", CreatedAt.AddHours(2));
        await SeedAsync(verified, admin, regular, fromVerified, fromAdmin, fromRegular);

        var response = await Client.GetAsync("/api/v1/listings?verifiedSellerOnly=true");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json))!;
        body.TotalCount.Should().Be(2);
        body.Items.Select(i => i.Id).Should().BeEquivalentTo(new[] { fromVerified.Id, fromAdmin.Id });
    }

    [Fact]
    public async Task Given_VerifiedSellerOnlyFalse_When_GettingListings_Then_ReturnsEveryListing()
    {
        var verified = Member.Create("Verificat", "ana@info.uaic.ro", CreatedAt).Value;
        var regular = Member.Create("Regular", "dan@yahoo.com", CreatedAt).Value;
        var fromVerified = PublishedListing(verified.Id, "Carte verificata");
        var fromRegular = PublishedListing(regular.Id, "Carte regular", CreatedAt.AddHours(1));
        await SeedAsync(verified, regular, fromVerified, fromRegular);

        var response = await Client.GetAsync("/api/v1/listings?verifiedSellerOnly=false");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await response.Content.ReadFromJsonAsync<GetListingsResponse>(Json))!;
        body.TotalCount.Should().Be(2);
    }
}
