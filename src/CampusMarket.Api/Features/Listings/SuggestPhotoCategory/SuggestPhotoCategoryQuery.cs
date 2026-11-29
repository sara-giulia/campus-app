using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Features.Listings.SuggestCategory;

namespace CampusMarket.Api.Features.Listings.SuggestPhotoCategory;

// Image: the first photo the seller picked in the form, before the listing exists (at most Photo.MaxSizeBytes + 1
// bytes are read). Nothing is saved: the photo is only looked at.
public sealed record SuggestPhotoCategoryQuery(byte[] Image) : IQuery<SuggestCategoryResponse>;
