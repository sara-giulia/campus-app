namespace CampusMarket.Api.Features.Listings.GetListingShare;

// The id comes from the route: GET /api/v1/listings/{id}/share
public sealed record GetListingShareRequest(Guid Id);
