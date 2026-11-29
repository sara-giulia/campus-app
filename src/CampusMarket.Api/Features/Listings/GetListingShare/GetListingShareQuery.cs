using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Listings.GetListingShare;

// Anonymous callers are allowed: a share link opened by WhatsApp or Facebook has no session.
// A draft listing is hidden from anonymous callers (handled by Listing.IsVisibleTo).
public sealed record GetListingShareQuery(Guid Id, Guid? RequesterId = null, bool IsAdmin = false)
    : IQuery<GetListingShareResponse>;
