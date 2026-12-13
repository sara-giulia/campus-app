using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.TwoFactor;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Features.Auth.Login;

public sealed class LoginHandler(
    IMemberRepository repository,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
    ITwoFactorChallengeRepository twoFactorChallenges,
    IEmailSender emailSender,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IOptions<LockoutOptions> lockoutOptions)
    : ICommandHandler<LoginCommand, LoginResponse>
{
    // Same error for a wrong email and a wrong password, so nobody can find out which emails exist.
    private static readonly Error InvalidCredentials =
        Error.Validation("Auth.InvalidCredentials", "The email or the password is wrong.");

    public async Task<Result<LoginResponse>> HandleAsync(LoginCommand command, CancellationToken ct)
    {
        var email = Email.Create(command.Email);
        if (email.IsFailure || string.IsNullOrEmpty(command.Password))
            return Result<LoginResponse>.Failure(InvalidCredentials);

        var members = await repository.GetAllAsync(ct);
        var member = members.FirstOrDefault(m => m.Email == email.Value);

        // Unknown emails are not tracked: there is no account to lock.
        if (member?.PasswordHash is null)
            return Result<LoginResponse>.Failure(InvalidCredentials);

        // A locked account answers exactly like a wrong password, even with the right one, and before any
        // 2FA challenge, so the answer tells nothing about the email or the lock.
        var now = timeProvider.GetUtcNow();
        if (member.IsLockedOut(now))
            return Result<LoginResponse>.Failure(InvalidCredentials);

        if (!passwordHasher.Verify(member.PasswordHash, command.Password))
        {
            var lockout = lockoutOptions.Value;
            var locked = member.RecordFailedLogin(now, lockout.MaxFailedAttempts, lockout.FailureWindow, lockout.LockoutDuration);
            repository.Update(member);
            // Nobody is signed in when the lock happens, so the actor is the System; the target is the member.
            if (locked)
                auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
                    now, null, AuditActorRole.System, AuditAction.AccountLocked,
                    AuditTargetType.Member, member.Id.ToString(), $"lockedUntil={member.LockedUntil:O}")));
            await unitOfWork.CommitAsync(ct);
            return Result<LoginResponse>.Failure(InvalidCredentials);
        }

        // Checked only after the password, so the answer never tells a stranger that an email has an account.
        if (member.IsSuspended(now))
            return Result<LoginResponse>.Failure(member.AccountSuspendedError());

        // The right password: earlier failures no longer count (saved by the commit of the 2FA or token branch).
        member.ClearFailedLogins();
        repository.Update(member);

        // Admin is always 2FA; every other member follows the IsTwoFactorEnabled flag they chose in the profile.
        if (member.IsTwoFactorRequired)
        {
            var (challenge, plain) = TwoFactorChallenge.Create(member.Id, now);
            twoFactorChallenges.Add(challenge);
            await unitOfWork.CommitAsync(ct);

            // The code is only sent, never logged or returned, so a copy of the database or of the logs
            // cannot be used to complete the login.
            await emailSender.SendAsync(
                member.Email.Value,
                TwoFactorEmail.Subject,
                TwoFactorEmail.Body(member.Name, plain),
                ct);

            return LoginResponse.WithChallenge(challenge.Id);
        }

        var (token, expiresAt) = tokenService.CreateToken(member);

        // Only the hash is saved; the plain refresh token is returned once, here.
        var refreshToken = tokenService.CreateRefreshToken();
        refreshTokens.Add(RefreshToken.Create(member.Id, refreshToken, now));
        await unitOfWork.CommitAsync(ct);

        return LoginResponse.WithTokens(token, expiresAt, refreshToken);
    }
}
