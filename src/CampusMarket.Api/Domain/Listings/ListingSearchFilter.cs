namespace CampusMarket.Api.Domain.Listings;

// The filters of the public listings search, combined with AND; null (or false) = that filter is off.
// Only Active listings with a category, a condition and a price are ever returned.
// ExcludedSellerIds: sellers whose listings are left out (suspended, blocked by the viewer).
// MinPrice and MaxPrice are inclusive. VerifiedSellerOnly: the seller has Member.IsStudentVerified.
public sealed record ListingSearchFilter(
    IReadOnlySet<Guid> ExcludedSellerIds,
    Category? Category = null,
    Condition? Condition = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    Guid? PickupPointId = null,
    bool VerifiedSellerOnly = false);
