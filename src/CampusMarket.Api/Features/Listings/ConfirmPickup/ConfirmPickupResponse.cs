namespace CampusMarket.Api.Features.Listings.ConfirmPickup;

// Confirmation success payload — the buyer's app shows "You received {ListingTitle}" and routes back home.
public sealed record ConfirmPickupResponse(Guid ListingId, string ListingTitle);
