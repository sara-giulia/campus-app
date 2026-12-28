using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Listings.GeneratePickupToken;

// Issued from the seller's listing page to produce a short-lived, signed QR for the handoff. The caller
// is the authenticated seller (or an Admin covering the sale); the handler checks that the listing is
// theirs and that the reservation is still active before returning a token.
public sealed record GeneratePickupTokenCommand(
    Guid ListingId,
    Guid ReservationId,
    Guid RequesterId,
    bool IsAdmin) : ICommand<GeneratePickupTokenResponse>;
