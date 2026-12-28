using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Listings.ConfirmPickup;

// Posted by the BUYER after scanning the seller's QR. The token binds the listing and the reservation
// server-side, so the body carries only the signed token; the buyer identity still comes from the JWT.
// RequesterId is the authenticated member calling the endpoint — the handler checks it matches the
// reservation holder before marking the sale confirmed.
public sealed record ConfirmPickupCommand(string Token, Guid RequesterId) : ICommand<ConfirmPickupResponse>;
