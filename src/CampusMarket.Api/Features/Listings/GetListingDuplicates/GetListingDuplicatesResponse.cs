using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings.GetListingDuplicates;

// Checked: false when the check could not run (the model is off or failed); Items is then empty and the
// seller publishes without a warning. Items: at most three listings of the same seller, the closest first.
// Similarity is between 0 and 1, two decimals.
public sealed record GetListingDuplicatesResponse(bool Checked, IReadOnlyList<DuplicateListingItem> Items);

public sealed record DuplicateListingItem(
    Guid Id,
    string Title,
    ListingStatus Status,
    decimal Price,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    double Similarity);
