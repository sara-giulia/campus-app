using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Pickup;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings.GeneratePickupToken;

// Validates the caller against the listing and the reservation, then issues a short-lived pickup token
// (PickupTokenService). The handler returns the same errors as ConfirmSale would, to avoid leaking the
// shape of the listing through a different error code — 404 for unknown, 403 for other sellers, and a
// Conflict when the reservation is not Active anymore.
public sealed class GeneratePickupTokenHandler(
    IListingRepository repository,
    IPickupTokenService tokens,
    TimeProvider timeProvider)
    : ICommandHandler<GeneratePickupTokenCommand, GeneratePickupTokenResponse>
{
    public async Task<Result<GeneratePickupTokenResponse>> HandleAsync(
        GeneratePickupTokenCommand command, CancellationToken ct)
    {
        var listing = await repository.GetByIdAsync(command.ListingId, ct);
        if (listing is null)
            return Result<GeneratePickupTokenResponse>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{command.ListingId}' was not found."));

        if (listing.SellerId != command.RequesterId && !command.IsAdmin)
            return Result<GeneratePickupTokenResponse>.Failure(
                Error.Forbidden("Listing.NotOwner", "Only the seller or an Admin can issue a pickup token for this listing."));

        var reservation = listing.Reservations.FirstOrDefault(r => r.Id == command.ReservationId);
        if (reservation is null)
            return Result<GeneratePickupTokenResponse>.Failure(
                Error.NotFound("Reservation.NotFound", $"Reservation '{command.ReservationId}' was not found on this listing."));

        if (reservation.Status != ReservationStatus.Active)
            return Result<GeneratePickupTokenResponse>.Failure(
                Error.Conflict("Reservation.NotActive", "Only an active reservation can be confirmed by QR."));

        var issued = tokens.Issue(command.ListingId, command.ReservationId, timeProvider.GetUtcNow());
        return new GeneratePickupTokenResponse(issued.Token, issued.ExpiresAt);
    }
}
