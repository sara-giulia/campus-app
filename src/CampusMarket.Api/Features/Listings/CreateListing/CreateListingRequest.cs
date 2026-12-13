using CampusMarket.Api.Common.Validation;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings.CreateListing;

/// <summary>
/// The JSON body of POST /api/v1/listings. The seller is the logged-in member, from the token.
/// The listing is created as a draft, so only Title is required: Category, Condition and Price may be left out
/// (null) and are required only when the draft is published (POST /api/v1/listings/{id}/publish).
/// See <see cref="ListingDraftInput"/> for the shared shape; the edge validation is shared with
/// <see cref="UpdateListing.UpdateListingRequest"/> via <c>ListingDraftValidation.CheckShape</c>.
/// </summary>
public sealed record CreateListingRequest(
    string Title,
    Category? Category,
    Condition? Condition,
    decimal? Price,
    string? Description = null,
    string? SuggestedCategory = null,
    Guid? PickupPointId = null,
    CustomPickupDto? CustomPickup = null)
    : ListingDraftInput(Title, Category, Condition, Price, Description, SuggestedCategory, PickupPointId, CustomPickup),
      IValidatable
{
    public Dictionary<string, string[]> Validate() => ListingDraftValidation.CheckShape(this);
}
