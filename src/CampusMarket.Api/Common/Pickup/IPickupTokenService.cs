namespace CampusMarket.Api.Common.Pickup;

// Signs and verifies the short-lived token embedded in the seller's pickup-confirmation QR. The token
// binds the listing and the reservation to a server-signed expiration, so a leaked QR cannot be reused
// once it ages out — the buyer still has to be logged in as the reservation holder for the confirmation
// to succeed. See PickupTokenService for the format; the interface stays small so a test can swap it.
public interface IPickupTokenService
{
    PickupTokenIssued Issue(Guid listingId, Guid reservationId, DateTimeOffset issuedAt);

    PickupTokenVerification Verify(string token, DateTimeOffset now);
}

public sealed record PickupTokenIssued(string Token, DateTimeOffset ExpiresAt);

public sealed record PickupTokenVerification(bool IsValid, Guid? ListingId, Guid? ReservationId, string? FailureCode);
