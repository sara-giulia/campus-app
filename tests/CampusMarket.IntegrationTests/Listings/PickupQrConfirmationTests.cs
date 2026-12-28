using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Listings.ConfirmPickup;
using CampusMarket.Api.Features.Listings.GeneratePickupToken;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Listings;

public sealed class PickupQrConfirmationTests : IntegrationTestBase
{
    private static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private static (Listing Listing, Reservation Reservation, Member Buyer) ReservedListing()
    {
        var buyer = Member.Create("Ana Popescu", "ana@student.ro", CreatedAt).Value;
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, CreatedAt)).Value;
        listing.Publish(DateTimeOffset.UtcNow.AddDays(30).ToMicroseconds());
        var reservation = listing.Reserve(buyer.Id, DateTimeOffset.UtcNow).Value;
        return (listing, reservation, buyer);
    }

    [Fact]
    public async Task Given_SellerIssuesTokenAndBuyerConfirms_When_FlowCompletes_Then_ListingSold()
    {
        var (listing, reservation, buyer) = ReservedListing();
        await SeedAsync(buyer, listing);

        AuthenticateAs(SellerId);
        var issueResponse = await Client.GetAsync($"/api/v1/listings/{listing.Id}/reservations/{reservation.Id}/pickup-token");
        issueResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var issued = (await issueResponse.Content.ReadFromJsonAsync<GeneratePickupTokenResponse>(Json))!;
        issued.Token.Should().NotBeNullOrEmpty();
        issued.ExpiresAt.Should().BeAfter(DateTimeOffset.UtcNow);

        AuthenticateAs(buyer.Id);
        var confirmResponse = await Client.PostAsJsonAsync("/api/v1/listings/pickup/confirm", new ConfirmPickupRequest(issued.Token), Json);
        confirmResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmed = (await confirmResponse.Content.ReadFromJsonAsync<ConfirmPickupResponse>(Json))!;
        confirmed.ListingId.Should().Be(listing.Id);
        confirmed.ListingTitle.Should().Be("Manual POO");

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking()
            .Include(l => l.Reservations).SingleAsync(l => l.Id == listing.Id));
        saved.Status.Should().Be(ListingStatus.Sold);
        saved.Reservations.Single().Status.Should().Be(ReservationStatus.Completed);
    }

    [Fact]
    public async Task Given_BuyerAsksForToken_When_Issuing_Then_Returns403Forbidden()
    {
        var (listing, reservation, buyer) = ReservedListing();
        await SeedAsync(buyer, listing);
        AuthenticateAs(buyer.Id);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/reservations/{reservation.Id}/pickup-token");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_OtherStudentConfirmsWithSellerToken_When_Confirming_Then_Returns403Forbidden()
    {
        var (listing, reservation, buyer) = ReservedListing();
        var intruder = Member.Create("Intruder", "in@student.ro", CreatedAt).Value;
        intruder = Member.Create(intruder.Name, intruder.Email.Value, CreatedAt).Value;
        await SeedAsync(buyer, intruder, listing);

        AuthenticateAs(SellerId);
        var issued = (await (await Client.GetAsync($"/api/v1/listings/{listing.Id}/reservations/{reservation.Id}/pickup-token"))
            .Content.ReadFromJsonAsync<GeneratePickupTokenResponse>(Json))!;

        AuthenticateAs(OtherStudentId);
        var response = await Client.PostAsJsonAsync("/api/v1/listings/pickup/confirm", new ConfirmPickupRequest(issued.Token), Json);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_TamperedToken_When_Confirming_Then_Returns400InvalidSignature()
    {
        var (listing, reservation, buyer) = ReservedListing();
        await SeedAsync(buyer, listing);

        AuthenticateAs(SellerId);
        var issued = (await (await Client.GetAsync($"/api/v1/listings/{listing.Id}/reservations/{reservation.Id}/pickup-token"))
            .Content.ReadFromJsonAsync<GeneratePickupTokenResponse>(Json))!;
        var parts = issued.Token.Split('.');
        parts[3] = "MDk4NzY1NDMyMTA5ODc2NTQzMjEwOTg3NjU0MzIxMDk";
        var tampered = string.Join('.', parts);

        AuthenticateAs(buyer.Id);
        var response = await Client.PostAsJsonAsync("/api/v1/listings/pickup/confirm", new ConfirmPickupRequest(tampered), Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Given_AnonymousCaller_When_IssuingToken_Then_Returns401()
    {
        var (listing, reservation, buyer) = ReservedListing();
        await SeedAsync(buyer, listing);

        var response = await Client.GetAsync($"/api/v1/listings/{listing.Id}/reservations/{reservation.Id}/pickup-token");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_AnonymousCaller_When_ConfirmingPickup_Then_Returns401()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/listings/pickup/confirm", new ConfirmPickupRequest("x.y.z.q"), Json);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
