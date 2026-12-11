using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Auth.Refresh;

public sealed class RefreshHandler(
    IRefreshTokenRepository refreshTokens,
    IMemberRepository members,
    ITokenService tokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<RefreshCommand, RefreshResponse>
{
    public async Task<Result<RefreshResponse>> HandleAsync(RefreshCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
            return Result<RefreshResponse>.Failure(RefreshToken.Invalid);

        var now = timeProvider.GetUtcNow();
        var stored = await refreshTokens.GetByHashAsync(RefreshToken.Hash(command.RefreshToken), ct);

        // Unknown, expired, revoked by logout or already used by an earlier refresh: the same 401.
        if (stored is null)
            return Result<RefreshResponse>.Failure(RefreshToken.Invalid);

        if (!stored.IsActive(now))
        {
            await RevokeSessionsIfReusedAsync(stored, now, ct);
            return Result<RefreshResponse>.Failure(RefreshToken.Invalid);
        }

        var member = await members.GetByIdAsync(stored.MemberId, ct);
        if (member is null)
            return Result<RefreshResponse>.Failure(RefreshToken.Invalid);

        // Suspending revokes every refresh token already; this covers a token created in between.
        // The token is used up, and the answer (401) says why, so the frontend can show it.
        if (member.IsSuspended(now))
        {
            stored.Revoke(now);
            refreshTokens.Update(stored);
            await unitOfWork.CommitAsync(ct);
            return Result<RefreshResponse>.Failure(member.AccountSuspendedError());
        }

        // Rotation: the old refresh token can never be used again. The revoke is a conditional update that
        // runs together with the insert of the new token in one transaction, so of two concurrent refreshes
        // with the same cookie only one revokes the old token and gets a new one; the other gets the 401.
        var newRefreshToken = tokenService.CreateRefreshToken();
        var (token, expiresAt) = tokenService.CreateToken(member);
        var rotated = false;

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (!await refreshTokens.TryRevokeAsync(stored.Id, now, ct))
                return;

            refreshTokens.Add(RefreshToken.Create(member.Id, newRefreshToken, now));
            await unitOfWork.CommitAsync(ct);
            rotated = true;
        }, ct);

        return rotated
            ? new RefreshResponse(token, expiresAt, newRefreshToken)
            : Result<RefreshResponse>.Failure(RefreshToken.Invalid);
    }

    // A rotated token presented again means two holders of the same token, so it may be stolen: every
    // session of the member ends. Rotation is the only action that revokes a token and creates one at the
    // same instant (see above); logout, password change or reset and suspension only revoke.
    // Not within ReuseGracePeriod of the rotation: then it is most likely a lost response, a second tab or a
    // retry of the same client, which gets the 401 and nothing else happens.
    private async Task RevokeSessionsIfReusedAsync(RefreshToken stored, DateTimeOffset now, CancellationToken ct)
    {
        if (stored.RevokedAt is not { } revokedAt
            || now - revokedAt < RefreshToken.ReuseGracePeriod
            || !await refreshTokens.ExistsCreatedAtAsync(stored.MemberId, revokedAt, ct))
            return;

        foreach (var session in await refreshTokens.GetActiveByMemberAsync(stored.MemberId, now, ct))
        {
            session.Revoke(now);
            refreshTokens.Update(session);
        }

        await unitOfWork.CommitAsync(ct);
    }
}