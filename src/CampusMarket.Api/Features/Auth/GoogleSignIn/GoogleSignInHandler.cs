using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Auth.TwoFactor;

namespace CampusMarket.Api.Features.Auth.GoogleSignIn;

public sealed class GoogleSignInHandler(
    IGoogleIdTokenVerifier verifier,
    IMemberRepository repository,
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
    ITwoFactorChallengeRepository twoFactorChallenges,
    IEmailSender emailSender,
    IAuditLogRepository auditLog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<GoogleSignInCommand, LoginResponse>
{
    public async Task<Result<LoginResponse>> HandleAsync(GoogleSignInCommand command, CancellationToken ct)
    {
        var verified = await verifier.VerifyAsync(command.IdToken, ct);
        if (verified.IsFailure)
            return Result<LoginResponse>.Failure(verified.Error);

        var payload = verified.Value;
        var emailResult = Email.Create(payload.Email);
        if (emailResult.IsFailure)
            return Result<LoginResponse>.Failure(emailResult.Error);

        var now = timeProvider.GetUtcNow();
        var members = await repository.GetAllAsync(ct);
        var existing = members.FirstOrDefault(m => m.Email == emailResult.Value);

        if (existing is not null)
            return await SignInExistingAsync(existing, now, ct);

        return await SignUpAsync(payload, emailResult.Value, now, ct);
    }

    private async Task<Result<LoginResponse>> SignInExistingAsync(Member member, DateTimeOffset now, CancellationToken ct)
    {
        if (member.IsSuspended(now))
            return Result<LoginResponse>.Failure(member.AccountSuspendedError());

        // Google sign-in follows the same 2FA policy as the password login:
        // the Admin role always gets an email code, every other member follows the flag.
        if (member.IsTwoFactorRequired)
            return await IssueTwoFactorChallengeAsync(member, now, ct);

        return await IssueTokensAsync(member, now, ct);
    }

    private async Task<Result<LoginResponse>> SignUpAsync(
        GoogleTokenPayload payload, Email email, DateTimeOffset now, CancellationToken ct)
    {
        var created = Member.Create(ResolveName(payload.Name, email.Value), email.Value, now);
        if (created.IsFailure)
            return Result<LoginResponse>.Failure(created.Error);

        var member = created.Value;
        var added = await repository.AddAsync(member, ct);
        if (!added)
            return Result<LoginResponse>.Failure(
                Error.Conflict("Member.Duplicate", $"A member with id '{member.Id}' already exists."));

        // Saved by the CommitAsync of IssueTokensAsync, with the new member. Signing in with Google to an
        // existing account is a login: not recorded (logins are traffic, too frequent for the audit log).
        auditLog.AddIfValid(AuditEntry.Create(new AuditEntry.NewAuditEntry(
            now, member.Id, AuditActorRole.Member, AuditAction.GoogleAccountCreated,
            AuditTargetType.Member, member.Id.ToString())));

        return await IssueTokensAsync(member, now, ct);
    }

    private async Task<Result<LoginResponse>> IssueTokensAsync(Member member, DateTimeOffset now, CancellationToken ct)
    {
        var (token, expiresAt) = tokenService.CreateToken(member);
        var refreshToken = tokenService.CreateRefreshToken();
        refreshTokens.Add(RefreshToken.Create(member.Id, refreshToken, now));
        await unitOfWork.CommitAsync(ct);
        return LoginResponse.WithTokens(token, expiresAt, refreshToken);
    }

    private async Task<Result<LoginResponse>> IssueTwoFactorChallengeAsync(Member member, DateTimeOffset now, CancellationToken ct)
    {
        var (challenge, plain) = TwoFactorChallenge.Create(member.Id, now);
        twoFactorChallenges.Add(challenge);
        await unitOfWork.CommitAsync(ct);

        await emailSender.SendAsync(
            member.Email.Value,
            TwoFactorEmail.Subject,
            TwoFactorEmail.Body(member.Name, plain),
            ct);

        return LoginResponse.WithChallenge(challenge.Id);
    }

    // Trims the Google-provided name into the 2-100 range Member.Create requires. When Google
    // did not send a name (whitespace), uses the local part of the email (before @), so the
    // auto-created profile has a human-readable label instead of being empty.
    private const int MaxNameLength = 100;
    private const int MinNameLength = 2;

    internal static string ResolveName(string rawName, string email)
    {
        var trimmed = rawName.Trim();
        // Stryker disable once Equality : at exactly MaxNameLength, trimmed[..MaxNameLength] is the same string, so > and >= give the same result
        if (trimmed.Length > MaxNameLength)
            return trimmed[..MaxNameLength];
        if (trimmed.Length >= MinNameLength)
            return trimmed;
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return email[..at];
    }
}
