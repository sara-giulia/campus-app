using CampusMarket.Api.Common.Validation;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings;

/// <summary>
/// Shared shape of the JSON bodies of POST /api/v1/listings (CreateListingRequest) and
/// PUT /api/v1/listings/{id} (UpdateListingRequest): a listing draft the seller or editor can fill in.
/// The Create route adds the seller from the token; Update adds the listing id and the caller's admin flag.
/// </summary>
/// <remarks>
/// Business rules (what a draft may leave null, what a published listing must have) stay in
/// Listing.Create/Publish/UpdateDetails. The edge validation shared by both requests is on the
/// derived records' Validate() methods (they all call ListingDraftValidation.CheckShape).
/// SuggestedCategory (optional): the category the suggestion endpoint showed to the seller. It is text,
/// not the enum, so a missing or unknown value never fails the request; it only feeds the training examples.
/// </remarks>
public abstract record ListingDraftInput(
    string Title,
    Category? Category,
    Condition? Condition,
    decimal? Price,
    string? Description = null,
    string? SuggestedCategory = null,
    Guid? PickupPointId = null,
    CustomPickupDto? CustomPickup = null);

// One copy of the shape checks that both CreateListingRequest and UpdateListingRequest need: title not
// blank, max lengths, price not negative. The architecture tests want every IValidatable sealed, so each
// request is sealed and keeps its own Validate() method that delegates here.
internal static class ListingDraftValidation
{
    public static Dictionary<string, string[]> CheckShape(ListingDraftInput input)
    {
        var errors = new ValidationErrors();

        if (string.IsNullOrWhiteSpace(input.Title))
            errors.Add(nameof(ListingDraftInput.Title), "Title is required.");
        else if (input.Title.Trim().Length > Listing.MaxTitleLength)
            errors.Add(nameof(ListingDraftInput.Title),
                $"Title must have at most {Listing.MaxTitleLength} characters.");

        if (input.Description is not null && input.Description.Trim().Length > Listing.MaxDescriptionLength)
            errors.Add(nameof(ListingDraftInput.Description),
                $"Description must have at most {Listing.MaxDescriptionLength} characters.");

        if (input.Price is < 0m)
            errors.Add(nameof(ListingDraftInput.Price), "Price must be 0 or greater.");

        return errors.ToDictionary();
    }
}
