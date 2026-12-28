namespace CampusMarket.Api.Features.Listings.ConfirmPickup;

// POST /api/v1/listings/pickup/confirm body — just the token scanned from the seller's QR.
public sealed record ConfirmPickupRequest(string Token);
