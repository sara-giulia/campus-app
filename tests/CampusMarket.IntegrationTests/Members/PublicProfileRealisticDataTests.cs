using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Members.GetPublicProfile;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using static CampusMarket.IntegrationTests.Offers.OfferTestData;

namespace CampusMarket.IntegrationTests.Members;

// A seller among other sellers, with listings in every status: only their Active listings, newest first.
public sealed class PublicProfileRealisticDataTests : IntegrationTestBase
{
    // Each listing gets its own creation time, so "newest first" does not depend on the ids.
    private static Listing Active(Guid sellerId, string title, decimal price, int hours)
    {
        var listing = Listing.Create(new Listing.NewListing(sellerId, title, Category.Textbook, Condition.Good, price, CreatedAt.AddHours(hours))).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        return listing;
    }

    [Fact]
    public async Task Given_SellerAmongOthersWithListingsInEveryStatus_When_GettingProfile_Then_Returns200WithOnlyTheirActiveNewestFirst()
    {
        // Arrange
        var seller = NewMember("Ion Ionescu", "ion@student.ro");
        var other = NewMember("Maria Ionescu", "maria@student.ro");
        var buyer = NewMember("Ana Popescu", "ana@student.ro");
        var old = Active(seller.Id, "Vechi", 10m, 1);
        var recent = Active(seller.Id, "Recent", 20m, 5);
        var draft = Listing.Create(new Listing.NewListing(seller.Id, "Ciorna", Category.Textbook, Condition.Good, 5m, CreatedAt)).Value;
        var hidden = Active(seller.Id, "Ascuns", 30m, 6);
        hidden.Hide();
        var reserved = Active(seller.Id, "Rezervat", 40m, 7);
        reserved.Reserve(buyer.Id, CreatedAt);
        var foreign = Active(other.Id, "Al altcuiva", 50m, 8);
        await SeedAsync(seller, other, buyer, old, recent, draft, hidden, reserved, foreign);

        // Act
        var response = await Client.GetAsync($"/api/v1/members/{seller.Id}/profile");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetPublicProfileResponse>(Json);
        body!.ActiveListings.Select(l => (l.Id, l.Title, l.Price)).Should().Equal(
            (recent.Id, "Recent", 20m),
            (old.Id, "Vechi", 10m));
    }
}
