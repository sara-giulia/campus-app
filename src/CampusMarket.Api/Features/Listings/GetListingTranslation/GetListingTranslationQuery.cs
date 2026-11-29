using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Listings.GetListingTranslation;

// RequesterId is null for an anonymous caller. OnlyActive is for the background service: a draft or a
// hidden listing is not translated ahead of time (it would spend DeepL characters for nobody).
public sealed record GetListingTranslationQuery(
    Guid Id, string? Lang, Guid? RequesterId = null, bool IsAdmin = false, bool OnlyActive = false)
    : IQuery<GetListingTranslationResponse>;
