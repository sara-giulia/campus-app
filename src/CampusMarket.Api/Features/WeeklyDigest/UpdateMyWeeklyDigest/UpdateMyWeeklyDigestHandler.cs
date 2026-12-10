using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.WeeklyDigest.UpdateMyWeeklyDigest;

// Turns the weekly digest email on or off for the signed-in member. Turning it on starts the first
// period now (Member.SetWeeklyDigest), so the first email comes a week later.
public sealed class UpdateMyWeeklyDigestHandler(
    IMemberRepository repository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<UpdateMyWeeklyDigestCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(UpdateMyWeeklyDigestCommand command, CancellationToken ct)
    {
        var member = await repository.GetByIdAsync(command.MemberId, ct);
        if (member is null)
            return Result<Guid>.Failure(
                Error.NotFound("Member.NotFound", $"Member '{command.MemberId}' was not found."));

        member.SetWeeklyDigest(command.Enabled, timeProvider.GetUtcNow());
        repository.Update(member);
        await unitOfWork.CommitAsync(ct);

        return member.Id;
    }
}
