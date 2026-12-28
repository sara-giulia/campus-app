using System.Globalization;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.Members;

public sealed class Member
{
    public Guid Id { get; private set; }
    // Stryker disable once String : the factory always sets Name, so the default value is never observable
    public string Name { get; private set; } = string.Empty;
    public Email Email { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    
    public string? PasswordHash { get; private set; }
    public MemberRole Role { get; private set; } = MemberRole.Student;

    public bool IsAdmin => Role == MemberRole.Admin;

    // Opt-in email-code 2FA for non-Admin members; Admin is always on (see IsTwoFactorRequired).
    // Flipped from the profile (PUT /members/me/two-factor) after the current password is verified.
    public bool IsTwoFactorEnabled { get; private set; }

    // The Admin role always requires 2FA; everyone else follows the IsTwoFactorEnabled flag.
    // Google sign-in later will also go through the 2FA step when this is true.
    public bool IsTwoFactorRequired => IsAdmin || IsTwoFactorEnabled;

    // How much time a weekly digest email covers.
    public static readonly TimeSpan DigestPeriod = TimeSpan.FromDays(7);

    // Opt-in weekly digest email, turned on or off from the profile (PUT /members/me/weekly-digest).
    public bool IsWeeklyDigestEnabled { get; private set; }

    // Start of the period the next digest covers: when the member opted in, then when the last
    // digest was made. Null while the digest is off.
    public DateTimeOffset? DigestPeriodStart { get; private set; }

    // The digest is due once a whole period has passed since DigestPeriodStart.
    public bool IsDigestDue(DateTimeOffset now) =>
        IsWeeklyDigestEnabled && DigestPeriodStart is { } start && now - start >= DigestPeriod;

    public const int MaxSuspensionReasonLength = 500;
    // A temporary suspension lasts at most this long; anything longer is a permanent one (no end date).
    public static readonly TimeSpan MaxSuspensionLength = TimeSpan.FromDays(365);

    // Set by an Admin (Features/Moderation/SuspendMember). SuspendedUntil null = permanent.
    // A temporary suspension ends by itself when SuspendedUntil passes (IsSuspended compares with the clock),
    // so no background job is needed; the fields stay as they were until the next suspension.
    public DateTimeOffset? SuspendedAt { get; private set; }
    public DateTimeOffset? SuspendedUntil { get; private set; }
    public string? SuspensionReason { get; private set; }
    public Guid? SuspendedById { get; private set; }

    public bool IsSuspended(DateTimeOffset now) =>
        SuspendedAt is not null && (SuspendedUntil is null || now < SuspendedUntil.Value);

    // Login lockout (OWASP, broken authentication): wrong passwords counted from the first one of the window;
    // reaching the limit locks the account until LockedUntil. Like a suspension, the lock ends by itself
    // (IsLockedOut compares with the clock). Unknown emails have no Member, so they are never tracked.
    public int FailedLoginCount { get; private set; }
    public DateTimeOffset? FirstFailedLoginAt { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }

    public bool IsLockedOut(DateTimeOffset now) => LockedUntil is not null && now < LockedUntil.Value;

    // Records a wrong password. A failure after the window of the first one starts a new window.
    // Returns true only when this failure locks the account (the caller writes the audit entry then).
    public bool RecordFailedLogin(DateTimeOffset now, int maxFailedAttempts, TimeSpan failureWindow, TimeSpan lockoutDuration)
    {
        if (IsLockedOut(now))
            return false;

        if (FirstFailedLoginAt is null || now - FirstFailedLoginAt.Value >= failureWindow)
        {
            FailedLoginCount = 0;
            FirstFailedLoginAt = now;
        }

        FailedLoginCount++;
        if (FailedLoginCount < maxFailedAttempts)
            return false;

        LockedUntil = now.Add(lockoutDuration);
        FailedLoginCount = 0;
        FirstFailedLoginAt = null;
        return true;
    }

    // After a successful login or a password reset: no failures and no lock.
    public void ClearFailedLogins()
    {
        FailedLoginCount = 0;
        FirstFailedLoginAt = null;
        LockedUntil = null;
    }

    // Student-verified badge: true when the member is an Admin or their email is from a recognized
    // university domain (see Email.StudentDomainSuffix). Computed — no column, no migration — so it
    // automatically follows a role change or an email update. Admins get the badge unconditionally.
    public bool IsStudentVerified => IsAdmin || Email.IsFromStudentDomain;

    // The profile picture: null without one. Every upload gets a new id, so the file names and the URL
    // change with the picture and a browser can cache it. The files are in IPhotoStorage under the member's id.
    public Guid? AvatarId { get; private set; }

    public static string AvatarFileName(Guid avatarId) => $"avatar-{avatarId}.webp";

    public static string AvatarThumbnailFileName(Guid avatarId) => $"avatar-{avatarId}.thumb.webp";

    public void SetAvatar(Guid avatarId) => AvatarId = avatarId;

    public void RemoveAvatar() => AvatarId = null;

    private Member() { }

    
    private static Result<string> ValidateName(string? name)
    {
        const string errorMessage = "Name must have between 2 and 100 characters.";

        if (string.IsNullOrWhiteSpace(name))
            return Result<string>.Failure(
                Error.Validation("Member.InvalidName", errorMessage));

        var trimmedName = name.Trim();

        if (trimmedName.Length < 2 || trimmedName.Length > 100)
            return Result<string>.Failure(
                Error.Validation("Member.InvalidName", errorMessage));

        return trimmedName;
    }


    public static Result<Member> Create(string name, string email, DateTimeOffset createdAt)
    {
        var nameResult = ValidateName(name);

        if (nameResult.IsFailure)
            return Result<Member>.Failure(nameResult.Error);

        var emailResult = Email.Create(email);

        if (emailResult.IsFailure)
            return Result<Member>.Failure(emailResult.Error);

        return new Member
        {
            Id = Guid.NewGuid(),
            Name = nameResult.Value,
            Email = emailResult.Value,
            CreatedAt = createdAt
        };
    }
    
    public static Result<Member> Register(
        string name,
        string email,
        string passwordHash,
        DateTimeOffset createdAt,
        MemberRole role = MemberRole.Student)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            return Result<Member>.Failure(
                Error.Validation("Member.PasswordRequired", "A password is required."));

        var created = Create(name, email, createdAt);

        if (created.IsFailure)
            return created;

        var member = created.Value;
        member.PasswordHash = passwordHash;
        member.Role = role;

        return member;
    }

    public Result<Member> Update(string name, string email)
    {
        var nameResult = ValidateName(name);

        if (nameResult.IsFailure)
            return Result<Member>.Failure(nameResult.Error);

        var emailResult = Email.Create(email);

        if (emailResult.IsFailure)
            return Result<Member>.Failure(emailResult.Error);

        Name = nameResult.Value;
        Email = emailResult.Value;

        return this;
    }

    // Turns email-code 2FA on or off for this member. The Admin role already requires it
    // (IsTwoFactorRequired), so turning it off there is a no-op — same answer whether the flag
    // ends true or false. The handler checks the current password before calling this.
    public void SetTwoFactorEnabled(bool enabled) => IsTwoFactorEnabled = enabled;

    // Turns the weekly digest on or off. Turning it on starts a new period now, so the first digest
    // comes a week later and covers only that week; sending the same value again changes nothing.
    public void SetWeeklyDigest(bool enabled, DateTimeOffset now)
    {
        if (enabled == IsWeeklyDigestEnabled)
            return;

        IsWeeklyDigestEnabled = enabled;
        DigestPeriodStart = enabled ? now : null;
    }

    // A digest was made (sent, or skipped because there was nothing to tell): the next one covers the time from now.
    public void StartNextDigestPeriod(DateTimeOffset now)
    {
        if (IsWeeklyDigestEnabled)
            DigestPeriodStart = now;
    }

    // Replaces the password hash; the handler checks the current password and the rules first.
    public Result<Member> ChangePassword(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash))
            return Result<Member>.Failure(
                Error.Validation("Member.PasswordRequired", "A password is required."));

        PasswordHash = newPasswordHash;
        return this;
    }

    // Only an Admin suspends (the endpoint needs the "Admin" policy). Always with a reason; until null = permanent,
    // otherwise a moment in the future, at most MaxSuspensionLength away. An Admin cannot be suspended.
    public Result<Member> Suspend(Guid adminId, string? reason, DateTimeOffset? until, DateTimeOffset now)
    {
        if (adminId == Id)
            return Result<Member>.Failure(
                Error.Forbidden("Suspension.Self", "You cannot suspend yourself."));

        if (IsAdmin)
            return Result<Member>.Failure(
                Error.Forbidden("Member.CannotSuspendAdmin", "An Admin cannot be suspended."));

        if (IsSuspended(now))
            return Result<Member>.Failure(
                Error.Conflict("Member.AlreadySuspended", "The member is already suspended. Lift the suspension first."));

        if (string.IsNullOrWhiteSpace(reason))
            return Result<Member>.Failure(
                Error.Validation("Suspension.ReasonEmpty", "Reason must not be empty."));
        if (reason.Trim().Length > MaxSuspensionReasonLength)
            return Result<Member>.Failure(
                Error.Validation("Suspension.ReasonTooLong", $"Reason must have at most {MaxSuspensionReasonLength} characters."));

        if (until is not null && until.Value <= now)
            return Result<Member>.Failure(
                Error.Validation("Suspension.UntilInPast", "The end of the suspension must be in the future."));
        if (until is not null && until.Value > now.Add(MaxSuspensionLength))
            return Result<Member>.Failure(
                Error.Validation("Suspension.TooLong",
                    $"A temporary suspension lasts at most {MaxSuspensionLength.TotalDays:0} days; leave the end empty for a permanent one."));

        SuspendedAt = now;
        SuspendedUntil = until;
        SuspensionReason = reason.Trim();
        SuspendedById = adminId;
        return this;
    }

    // An Admin ends the suspension before its date (or a permanent one). A suspension that already
    // ended by itself cannot be lifted.
    public Result<Member> LiftSuspension(DateTimeOffset now)
    {
        if (!IsSuspended(now))
            return Result<Member>.Failure(
                Error.Conflict("Member.NotSuspended", "The member is not suspended."));

        SuspendedAt = null;
        SuspendedUntil = null;
        SuspensionReason = null;
        SuspendedById = null;
        return this;
    }

    // The answer of login (403) and refresh (401) for a suspended member. The reason is not in it: it was
    // sent by email to the member only.
    public Error AccountSuspendedError() =>
        Error.Forbidden(AccountSuspendedCode, SuspendedUntil is { } until
            ? $"This account is suspended until {until.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC."
            : "This account is suspended permanently.");

    public const string AccountSuspendedCode = "Auth.AccountSuspended";
}
