using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Listings.GeneratePickupToken;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Listings.GeneratePickupToken;

public class GeneratePickupTokenHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BuyerId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherMemberId = new("33333333-3333-3333-3333-333333333333");

    private static (Listing Listing, Reservation Reservation) ReservedListing()
    {
        var listing = Listing.Create(new Listing.NewListing(SellerId, "Algebra book", Category.Textbook, Condition.Good, 25m, Now)).Value;
        listing.Publish(Now.AddDays(30));
        var reservation = listing.Reserve(BuyerId, Now).Value;
        return (listing, reservation);
    }

    private static GeneratePickupTokenHandler Build(FakeListingRepository repository, FakePickupTokenService? tokens = null)
    {
        return new GeneratePickupTokenHandler(repository, tokens ?? new FakePickupTokenService(), new FixedTimeProvider(Now));
    }

    [Fact]
    public async Task Given_SellersActiveReservation_When_Issuing_Then_ReturnsTokenFromService()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var tokens = new FakePickupTokenService { IssuedToken = "signed.token", IssuedExpiresAt = Now.AddMinutes(15) };
        var handler = Build(repo, tokens);
        var command = new GeneratePickupTokenCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Token.Should().Be("signed.token");
        result.Value.ExpiresAt.Should().Be(Now.AddMinutes(15));
        tokens.IssuedForListingId.Should().Be(listing.Id);
        tokens.IssuedForReservationId.Should().Be(reservation.Id);
    }

    [Fact]
    public async Task Given_AdminOnAnyListing_When_Issuing_Then_ReturnsToken()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var handler = Build(repo);
        var command = new GeneratePickupTokenCommand(listing.Id, reservation.Id, OtherMemberId, true);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Given_UnknownListing_When_Issuing_Then_ReturnsNotFound()
    {
        var repo = new FakeListingRepository();
        var handler = Build(repo);
        var unknownListingId = Guid.NewGuid();
        var command = new GeneratePickupTokenCommand(unknownListingId, Guid.NewGuid(), SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Listing.NotFound");
        result.Error.Message.Should().Be($"Listing '{unknownListingId}' was not found.");
    }

    [Fact]
    public async Task Given_OtherMember_When_Issuing_Then_ReturnsForbidden()
    {
        var (listing, reservation) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var handler = Build(repo);
        var command = new GeneratePickupTokenCommand(listing.Id, reservation.Id, OtherMemberId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be("Listing.NotOwner");
        result.Error.Message.Should().Be("Only the seller or an Admin can issue a pickup token for this listing.");
    }

    [Fact]
    public async Task Given_UnknownReservationId_When_Issuing_Then_ReturnsReservationNotFound()
    {
        var (listing, _) = ReservedListing();
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var handler = Build(repo);
        var unknownReservationId = Guid.NewGuid();
        var command = new GeneratePickupTokenCommand(listing.Id, unknownReservationId, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Reservation.NotFound");
        result.Error.Message.Should().Be($"Reservation '{unknownReservationId}' was not found on this listing.");
    }

    [Fact]
    public async Task Given_CancelledReservation_When_Issuing_Then_ReturnsConflict()
    {
        var (listing, reservation) = ReservedListing();
        listing.CancelReservation(reservation.Id);
        var repo = new FakeListingRepository();
        repo.Items[listing.Id] = listing;
        var handler = Build(repo);
        var command = new GeneratePickupTokenCommand(listing.Id, reservation.Id, SellerId, false);

        var result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Reservation.NotActive");
        result.Error.Message.Should().Be("Only an active reservation can be confirmed by QR.");
    }
}
