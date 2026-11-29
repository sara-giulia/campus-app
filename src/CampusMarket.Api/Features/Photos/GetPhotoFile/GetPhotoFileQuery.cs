using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Photos.GetPhotoFile;

// Thumbnail: the small file for the lists; a photo without one (generated, or uploaded before the
// thumbnails) sends its image instead, so the URL always works.
public sealed record GetPhotoFileQuery(Guid PhotoId, bool Thumbnail = false) : IQuery<PhotoFile>;

// How the endpoint answers the GET. Either the image stream (local storage, the endpoint streams it and
// closes it) or a public URL (S3-compatible storage, the endpoint answers 302 and the browser downloads
// it from the bucket). Exactly one of Content and RedirectUrl is set.
public sealed record PhotoFile(Stream? Content, string ContentType, string? RedirectUrl = null);
