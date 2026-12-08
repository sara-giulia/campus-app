using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Features.Photos.GetPhotoFile;

namespace CampusMarket.Api.Features.Members.GetAvatarFile;

public sealed record GetAvatarFileQuery(Guid MemberId, Guid AvatarId, bool Thumbnail = false) : IQuery<PhotoFile>;
