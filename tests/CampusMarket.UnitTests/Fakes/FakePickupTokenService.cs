using CampusMarket.Api.Common.Pickup;

namespace CampusMarket.UnitTests.Fakes;

// Deterministic IPickupTokenService for handler tests: Issue stamps a token the test can predict and
// the fake Verify knows how to accept; Verify can also be told to refuse the next call for the "QR
// expired" / "QR signed by someone else" paths.
public sealed class FakePickupTokenService : IPickupTokenService
{
    public Guid IssuedForListingId { get; private set; }
    public Guid IssuedForReservationId { get; private set; }
    public DateTimeOffset IssuedExpiresAt { get; set; } = DateTimeOffset.Parse("2099-01-01T00:00:00Z");
    public string IssuedToken { get; set; } = "fake.pickup.token";

    public PickupTokenVerification? NextVerification { get; set; }
    public string? LastVerifiedToken { get; private set; }

    public PickupTokenIssued Issue(Guid listingId, Guid reservationId, DateTimeOffset issuedAt)
    {
        IssuedForListingId = listingId;
        IssuedForReservationId = reservationId;
        return new PickupTokenIssued(IssuedToken, IssuedExpiresAt);
    }

    public PickupTokenVerification Verify(string token, DateTimeOffset now)
    {
        LastVerifiedToken = token;
        return NextVerification ?? new PickupTokenVerification(true, IssuedForListingId, IssuedForReservationId, null);
    }
}
