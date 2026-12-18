using System.Net;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static CampusMarket.IntegrationTests.Offers.OfferTestData;

namespace CampusMarket.IntegrationTests.Offers;

// The buyer's active reservations are counted in the database: only this buyer's Active ones count.
public sealed class AcceptOfferReservationLimitTests : IntegrationTestBase
{
    private readonly Member _seller = NewMember("Ion Ionescu", "ion@student.ro");
    private readonly Member _buyer = NewMember("Ana Popescu", "ana@student.ro");
    private readonly Member _busyBuyer = NewMember("Maria Ionescu", "maria@student.ro");

    private Listing Reserved(Guid buyerId, string title, bool cancel = false, bool sell = false)
    {
        var listing = ActiveListing(_seller.Id, title);
        var reservation = listing.Reserve(buyerId, CreatedAt).Value;
        if (cancel)
            listing.CancelReservation(reservation.Id);
        if (sell)
            listing.ConfirmSale(reservation.Id, CreatedAt);
        return listing;
    }

    [Fact]
    public async Task Given_BuyerWithTwoActiveAndTwoFinishedReservationsWhileAnotherBuyerHoldsThree_When_SellerAccepts_Then_Returns200()
    {
        // Arrange
        var target = ActiveListing(_seller.Id, "Algebra");
        var offer = BuyerOffer(target, _buyer.Id, 90m);
        await SeedAsync(_seller, _buyer, _busyBuyer, target, offer,
            Reserved(_buyer.Id, "Active one"), Reserved(_buyer.Id, "Active two"),
            Reserved(_buyer.Id, "Cancelled", cancel: true), Reserved(_buyer.Id, "Sold", sell: true),
            Reserved(_busyBuyer.Id, "Maria one"), Reserved(_busyBuyer.Id, "Maria two"), Reserved(_busyBuyer.Id, "Maria three"));
        AuthenticateAs(_seller.Id);

        // Act
        var response = await Client.PostAsync($"/api/v1/offers/{offer.Id}/accept", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().Include(l => l.Reservations)
            .SingleAsync(l => l.Id == target.Id));
        saved.Status.Should().Be(ListingStatus.Reserved);
        saved.Reservations.Should().ContainSingle().Which.MemberId.Should().Be(_buyer.Id);
        (await QueryDbAsync(db => db.Set<Offer>().AsNoTracking().SingleAsync())).Status.Should().Be(OfferStatus.Accepted);
    }

    [Fact]
    public async Task Given_BuyerWithThreeActiveReservationsAmongManyListings_When_SellerAccepts_Then_Returns400AndKeepsListingActive()
    {
        // Arrange
        var target = ActiveListing(_seller.Id, "Algebra");
        var offer = BuyerOffer(target, _buyer.Id, 90m);
        await SeedAsync(_seller, _buyer, _busyBuyer, target, offer,
            Reserved(_buyer.Id, "Active one"), Reserved(_buyer.Id, "Active two"), Reserved(_buyer.Id, "Active three"),
            Reserved(_busyBuyer.Id, "Maria one"), ActiveListing(_seller.Id, "Untouched"));
        AuthenticateAs(_seller.Id);

        // Act
        var response = await Client.PostAsync($"/api/v1/offers/{offer.Id}/accept", content: null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Offer.BuyerReservationLimit");
        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync(l => l.Id == target.Id));
        saved.Status.Should().Be(ListingStatus.Active);
        (await QueryDbAsync(db => db.Set<Offer>().AsNoTracking().SingleAsync())).Status.Should().Be(OfferStatus.Pending);
    }
}
