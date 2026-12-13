using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings.UpdateListing;

/// <summary>
/// The JSON body of PUT /api/v1/listings/{id}. The id comes from the route.
/// On a draft only Title is required (Category, Condition and Price may be null); a listing that is not a
/// draft must keep all three. See <see cref="ListingDraftInput"/> for the shared shape and the edge validation.
/// </summary>
public sealed record UpdateListingRequest(
    string Title,
    Category? Category,
    Condition? Condition,
    decimal? Price,
    string? Description = null,
    string? SuggestedCategory = null,
    Guid? PickupPointId = null,
    CustomPickupDto? CustomPickup = null)
    : ListingDraftInput(Title, Category, Condition, Price, Description, SuggestedCategory, PickupPointId, CustomPickup);
