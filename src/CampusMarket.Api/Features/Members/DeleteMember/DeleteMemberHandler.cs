using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.DeleteMember;

public sealed class DeleteMemberHandler(
    IMemberRepository repository,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IPhotoStorage storage)
    : ICommandHandler<DeleteMemberCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(
        DeleteMemberCommand command, CancellationToken ct)
    {
        var member = await repository.GetByIdAsync(command.Id, ct);

        if (member is null)
            return Result<Guid>.Failure(
                Error.NotFound("Member.NotFound", $"Member '{command.Id}' was not found."));

        if (member.Id != command.RequesterId && !command.IsAdmin)
            return Result<Guid>.Failure(
                Error.Forbidden("Member.NotOwner", "Only the member or an Admin can delete this profile."));

        repository.Delete(member);
        // The entry keeps only the ids (no name or email), and has no foreign key, so it outlives the member.
        // Deleting someone else needs the Admin rights; deleting oneself is a Member action, even for an Admin.
        var byAdmin = member.Id != command.RequesterId;
        auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            timeProvider.GetUtcNow(), command.RequesterId,
            byAdmin ? AuditActorRole.Admin : AuditActorRole.Member, AuditAction.MemberDeleted,
            AuditTargetType.Member, member.Id.ToString(), byAdmin ? "by=admin" : "by=self")));
        await unitOfWork.CommitAsync(ct);

        // The profile picture is not left behind. Not cancelled: the member is already deleted.
        if (member.AvatarId is { } avatarId)
        {
            await storage.DeleteAsync(member.Id, Member.AvatarFileName(avatarId), CancellationToken.None);
            await storage.DeleteAsync(member.Id, Member.AvatarThumbnailFileName(avatarId), CancellationToken.None);
        }

        return member.Id;
    }
}
