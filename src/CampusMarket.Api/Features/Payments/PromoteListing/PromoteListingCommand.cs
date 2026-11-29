using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Payments;

namespace CampusMarket.Api.Features.Payments.PromoteListing;

// Only the seller promotes a listing (an Admin does not pay for someone else), so the command
// has no IsAdmin.
public sealed record PromoteListingCommand(Guid ListingId, Guid RequesterId) : ICommand<StripeCheckoutSessionResult>;
