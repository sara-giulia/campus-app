using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings.GetListings;

public sealed record GetListingsResponse(IReadOnlyList<GetListingsItem> Items, int Count, int TotalCount, int Page, int PageSize);

public sealed record GetListingsItem(
    Guid Id,
    Guid SellerId,
    string Title,
    Category Category,
    Condition Condition,
    decimal Price,
    ListingStatus Status,
    Guid? PickupPointId,
    CustomPickupDto? CustomPickup,
    // True while the paid "Promovează 7 zile" promotion is still running; the frontend renders the
    // "Promovat" label when it is true.
    bool IsPromoted,
    // True when the seller has the Student-verified badge (Admin or a university-domain email —
    // Member.IsStudentVerified). The listing card renders a small badge next to the seller's name.
    bool SellerStudentVerified = false,
    // How the search found it (Text or Meaning); null when there is no search.
    SearchMatch? Match = null)
{
    public static GetListingsItem From(Listing listing, SearchMatch? match, DateTimeOffset currentTime, bool sellerStudentVerified) => new(
        listing.Id,
        listing.SellerId,
        listing.Title,
        // Never a draft (only published listings are favorited or searched), so all three are set.
        listing.Category!.Value,
        listing.Condition!.Value,
        listing.Price!.Amount,
        listing.Status,
        listing.PickupPointId,
        CustomPickupDto.From(listing.CustomPickup),
        listing.IsPromotedAt(currentTime),
        sellerStudentVerified,
        match);
}
