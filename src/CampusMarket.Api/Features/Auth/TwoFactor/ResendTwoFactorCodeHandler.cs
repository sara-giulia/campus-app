using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Auth.TwoFactor;

// Issues a new 6-digit code on the same challengeId, invalidates the old one, resets attempts and the clock.
// Throttled to one per minute per challenge (TwoFactorChallenge.ResendCooldown) so the endpoint cannot be
// used to spam the member's inbox. An unknown id returns the same shape as a real resend (no email sent)
// so the response cannot be used to probe challenge ids.
public sealed class ResendTwoFactorCodeHandler(
    ITwoFactorChallengeRepository challenges,
    IMemberRepository members,
    IEmailSender emailSender,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<ResendTwoFactorCodeCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(ResendTwoFactorCodeCommand command, CancellationToken ct)
    {
        var challenge = await challenges.GetByIdAsync(command.ChallengeId, ct);
        if (challenge is null)
            return command.ChallengeId;

        var now = timeProvider.GetUtcNow();
        var resend = challenge.Resend(now);
        if (resend.IsFailure)
            return Result<Guid>.Failure(resend.Error);

        var member = await members.GetByIdAsync(challenge.MemberId, ct);
        if (member is null)
            return command.ChallengeId;

        challenges.Update(challenge);
        await unitOfWork.CommitAsync(ct);

        await emailSender.SendAsync(
            member.Email.Value,
            TwoFactorEmail.Subject,
            TwoFactorEmail.Body(member.Name, resend.Value),
            ct);

        return command.ChallengeId;
    }
}
