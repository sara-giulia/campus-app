using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.DeleteMyAvatar;

// Removing a picture that is not there succeeds too, so the call can be repeated.
public sealed class DeleteMyAvatarHandler(IMemberRepository members, IPhotoStorage storage, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteMyAvatarCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(DeleteMyAvatarCommand command, CancellationToken ct)
    {
        var member = await members.GetByIdAsync(command.MemberId, ct);
        if (member is null)
            return Result<Guid>.Failure(
                Error.NotFound("Member.NotFound", $"Member '{command.MemberId}' was not found."));

        if (member.AvatarId is not { } avatarId)
            return member.Id;

        member.RemoveAvatar();
        members.Update(member);
        await unitOfWork.CommitAsync(ct);

        await storage.DeleteAsync(member.Id, Member.AvatarFileName(avatarId), CancellationToken.None);
        await storage.DeleteAsync(member.Id, Member.AvatarThumbnailFileName(avatarId), CancellationToken.None);

        return member.Id;
    }
}
