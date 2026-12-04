using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Listings.GetListingOgImage;

// The og:image of a share preview, fetched anonymously by WhatsApp and Facebook.
public sealed record GetListingOgImageQuery(Guid Id, Guid? RequesterId = null, bool IsAdmin = false)
    : IQuery<byte[]>;
