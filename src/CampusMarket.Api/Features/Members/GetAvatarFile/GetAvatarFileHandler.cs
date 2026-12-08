using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Photos.GetPhotoFile;

namespace CampusMarket.Api.Features.Members.GetAvatarFile;

public sealed class GetAvatarFileHandler(IMemberRepository members, IPhotoStorage storage)
    : IQueryHandler<GetAvatarFileQuery, PhotoFile>
{
    public async Task<Result<PhotoFile>> HandleAsync(GetAvatarFileQuery query, CancellationToken ct)
    {
        var member = await members.GetByIdAsync(query.MemberId, ct);

        // Only the current picture: the URL of a replaced or removed one is "not found".
        if (member is not null && member.AvatarId == query.AvatarId)
        {
            var fileName = query.Thumbnail
                ? Member.AvatarThumbnailFileName(query.AvatarId)
                : Member.AvatarFileName(query.AvatarId);

            if (storage.TryGetPublicUrl(member.Id, fileName) is { } publicUrl)
                return new PhotoFile(Content: null, PhotoFormat.WebP.ContentType, publicUrl);

            if (await storage.OpenReadAsync(member.Id, fileName, ct) is { } content)
                return new PhotoFile(content, PhotoFormat.WebP.ContentType);
        }

        return Result<PhotoFile>.Failure(
            Error.NotFound("Avatar.NotFound", "The profile picture was not found."));
    }
}
