using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.Api.Features.Members.UploadMyAvatar;

// Sets or replaces the picture. Same checks and processing as a listing photo (Photo.CheckImage,
// IPhotoProcessor): WebP image and thumbnail, without EXIF.
public sealed class UploadMyAvatarHandler(
    IMemberRepository members,
    IPhotoProcessor processor,
    IPhotoStorage storage,
    IUnitOfWork unitOfWork)
    : ICommandHandler<UploadMyAvatarCommand, UploadMyAvatarResponse>
{
    public async Task<Result<UploadMyAvatarResponse>> HandleAsync(UploadMyAvatarCommand command, CancellationToken ct)
    {
        var member = await members.GetByIdAsync(command.MemberId, ct);
        if (member is null)
            return Result<UploadMyAvatarResponse>.Failure(
                Error.NotFound("Member.NotFound", $"Member '{command.MemberId}' was not found."));

        var imageError = Photo.CheckImage(command.Content);
        if (imageError is not null)
            return Result<UploadMyAvatarResponse>.Failure(imageError);

        var processed = processor.Process(command.Content);
        if (processed.IsFailure)
            return Result<UploadMyAvatarResponse>.Failure(processed.Error);

        var previous = member.AvatarId;
        var avatarId = Guid.NewGuid();

        // The files first: if saving the row fails, unused files are left, never a row without its files.
        try
        {
            await storage.SaveAsync(member.Id, Member.AvatarFileName(avatarId), processed.Value.Image, PhotoFormat.WebP.ContentType, ct);
            await storage.SaveAsync(member.Id, Member.AvatarThumbnailFileName(avatarId), processed.Value.Thumbnail, PhotoFormat.WebP.ContentType, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result<UploadMyAvatarResponse>.Failure(
                Error.Validation("Photo.StorageFailed", "The photo could not be saved. Try again later."));
        }

        member.SetAvatar(avatarId);
        members.Update(member);
        await unitOfWork.CommitAsync(ct);

        // The old files only after the save. Not cancelled any more: the new picture is already saved.
        if (previous is { } old)
        {
            await storage.DeleteAsync(member.Id, Member.AvatarFileName(old), CancellationToken.None);
            await storage.DeleteAsync(member.Id, Member.AvatarThumbnailFileName(old), CancellationToken.None);
        }

        return new UploadMyAvatarResponse(AvatarUrls.For(member)!);
    }
}
