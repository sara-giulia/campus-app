using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.UpdateMyTwoFactor;

// Turns email-code 2FA on or off for the signed-in member. The current password must be right
// (same error code as a wrong login password). Admin always has 2FA on — Member.IsTwoFactorRequired
// enforces that whatever the stored flag says; writing false there is still accepted but keeps
// having no effect on sign-in. The GET of the profile shows "always on" for Admin regardless.
public sealed class UpdateMyTwoFactorHandler(
    IMemberRepository repository,
    IPasswordHasher passwordHasher,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<UpdateMyTwoFactorCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(UpdateMyTwoFactorCommand command, CancellationToken ct)
    {
        var member = await repository.GetByIdAsync(command.MemberId, ct);
        if (member is null)
            return Result<Guid>.Failure(
                Error.NotFound("Member.NotFound", $"Member '{command.MemberId}' was not found."));

        if (member.PasswordHash is null || !passwordHasher.Verify(member.PasswordHash, command.CurrentPassword))
            return Result<Guid>.Failure(
                Error.Validation("Auth.InvalidCredentials", "The email or the password is wrong."));

        // Only a real change is recorded: sending the same value again changes nothing.
        var changed = member.IsTwoFactorEnabled != command.Enabled;
        member.SetTwoFactorEnabled(command.Enabled);
        repository.Update(member);
        if (changed)
            auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
                timeProvider.GetUtcNow(), member.Id, AuditActorRole.Member,
                command.Enabled ? AuditAction.TwoFactorEnabled : AuditAction.TwoFactorDisabled,
                AuditTargetType.Member, member.Id.ToString())));
        await unitOfWork.CommitAsync(ct);

        return member.Id;
    }
}
