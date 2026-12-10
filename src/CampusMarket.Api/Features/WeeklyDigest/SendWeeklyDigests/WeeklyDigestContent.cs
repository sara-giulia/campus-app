namespace CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

// What one member's weekly digest tells them, gathered by SendWeeklyDigestsHandler and written out by WeeklyDigestEmail.
public sealed record WeeklyDigestContent(
    string MemberName,
    IReadOnlyList<DigestPriceChange> PriceChanges,
    IReadOnlyList<DigestListing> NewListings,
    IReadOnlyList<DigestLostOffer> LostOffers)
{
    // Nothing happened in the week: no email is sent.
    public bool IsEmpty => PriceChanges.Count == 0 && NewListings.Count == 0 && LostOffers.Count == 0;
}

// A favorite whose price is different from the one the member last saw.
public sealed record DigestPriceChange(Guid ListingId, string Title, decimal OldPrice, decimal NewPrice);

// A listing announced for one of the member's saved searches during the week, still on sale.
public sealed record DigestListing(Guid ListingId, string Title, decimal Price);

// One of the member's own offers that was turned down during the week.
public sealed record DigestLostOffer(Guid ListingId, string Title, decimal Amount);
