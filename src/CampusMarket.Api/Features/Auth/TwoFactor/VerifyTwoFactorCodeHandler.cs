using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;

namespace CampusMarket.Api.Features.Auth.TwoFactor;

// Completes the login started by POST /auth/login when the member has 2FA on.
// Wrong code → Auth.InvalidTwoFactorCode (attempts counted).
// Expired, used, too many attempts, unknown id, or a member whose 2FA flag has since flipped off
// → Auth.TwoFactorChallengeExpired (same answer for all so no one can tell which it was).
// Success → the normal LoginResponse (access + refresh token), same as a one-step login.
public sealed class VerifyTwoFactorCodeHandler(
    ITwoFactorChallengeRepository challenges,
    IMemberRepository members,
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<VerifyTwoFactorCodeCommand, LoginResponse>
{
    public async Task<Result<LoginResponse>> HandleAsync(VerifyTwoFactorCodeCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.Code))
            return Result<LoginResponse>.Failure(TwoFactorChallenge.InvalidCode);

        var now = timeProvider.GetUtcNow();
        var challenge = await challenges.GetByIdAsync(command.ChallengeId, ct);
        if (challenge is null)
            return Result<LoginResponse>.Failure(TwoFactorChallenge.Expired);

        if (!challenge.IsValid(now))
            return Result<LoginResponse>.Failure(TwoFactorChallenge.Expired);

        if (!challenge.TryConsume(command.Code, now))
        {
            // Save the incremented attempt count so a brute force stops at MaxAttempts
            // even across different requests.
            challenges.Update(challenge);
            await unitOfWork.CommitAsync(ct);
            return Result<LoginResponse>.Failure(TwoFactorChallenge.InvalidCode);
        }

        var member = await members.GetByIdAsync(challenge.MemberId, ct);
        if (member is null)
            return Result<LoginResponse>.Failure(TwoFactorChallenge.Expired);

        // A member whose role/flag changed between login and verify, or who was suspended
        // in between, should not receive tokens through a stale challenge.
        if (member.IsSuspended(now))
            return Result<LoginResponse>.Failure(member.AccountSuspendedError());

        var (token, expiresAt) = tokenService.CreateToken(member);
        var refreshToken = tokenService.CreateRefreshToken();
        refreshTokens.Add(RefreshToken.Create(member.Id, refreshToken, now));

        challenges.Update(challenge);
        await unitOfWork.CommitAsync(ct);

        return LoginResponse.WithTokens(token, expiresAt, refreshToken);
    }
}
