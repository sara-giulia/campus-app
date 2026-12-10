using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Auth.Login;

public class LoginHandlerLockoutTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Error InvalidCredentials =
        new("Auth.InvalidCredentials", "The email or the password is wrong.", ErrorType.Validation);
    private const string Email = "ana@campus.ro";
    private const string Password = "secret12";
    private const string WrongPassword = "wrong-password";

    private readonly Member _member;
    private readonly FakeMemberRepository _members = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeTokenService _tokens = new();
    private readonly FakeRefreshTokenRepository _refreshTokens = new();
    private readonly FakeTwoFactorChallengeRepository _twoFactor = new();
    private readonly FakeEmailSender _emails = new();
    private readonly FakeAuditLogRepository _auditLog = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly MovableTimeProvider _clock = new(Now);

    public LoginHandlerLockoutTests()
    {
        _member = Member.Register("Ana Pop", Email, _hasher.Hash(Password), Now.AddDays(-30)).Value;
        _members.Items[_member.Id] = _member;
    }

    private LoginHandler BuildHandler(LockoutOptions? options = null) =>
        new(_members, _hasher, _tokens, _refreshTokens, _twoFactor, _emails, _auditLog, _unitOfWork, _clock,
            Options.Create(options ?? new LockoutOptions()));

    private Task<Result<LoginResponse>> LoginAsync(string password, string email = Email) =>
        BuildHandler().HandleAsync(new LoginCommand(email, password), CancellationToken.None);

    private async Task FailAsync(int times, string email = Email)
    {
        for (var i = 0; i < times; i++)
            await LoginAsync(WrongPassword, email);
    }

    // Locks the member through the domain (one failure with a limit of 1), outside the handler.
    private void LockMember() =>
        _member.RecordFailedLogin(Now, 1, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15));

    [Fact]
    public async Task Given_RightAccount_When_LoggingInWithWrongPassword_Then_RecordsOneFailureAndSavesIt()
    {
        var result = await LoginAsync(WrongPassword);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidCredentials);
        _member.FailedLoginCount.Should().Be(1);
        _member.FirstFailedLoginAt.Should().Be(Now);
        _member.LockedUntil.Should().BeNull();
        _members.UpdateCount.Should().Be(1);
        _unitOfWork.SaveCount.Should().Be(1);
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_FourFailures_When_Reading_Then_AccountIsNotLockedAndNothingIsAudited()
    {
        await FailAsync(4);

        _member.FailedLoginCount.Should().Be(4);
        _member.IsLockedOut(Now).Should().BeFalse();
        _auditLog.Items.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(4);
    }

    [Fact]
    public async Task Given_FourFailures_When_FifthWrongPassword_Then_LocksForFifteenMinutesAndAnswersInvalidCredentials()
    {
        await FailAsync(4);

        var result = await LoginAsync(WrongPassword);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidCredentials);
        _member.LockedUntil.Should().Be(Now.AddMinutes(15));
        _member.IsLockedOut(Now).Should().BeTrue();
        _members.UpdateCount.Should().Be(5);
        _unitOfWork.SaveCount.Should().Be(5);
    }

    [Fact]
    public async Task Given_FourFailures_When_FifthWrongPassword_Then_WritesOneAccountLockedAuditEntry()
    {
        await FailAsync(4);

        await LoginAsync(WrongPassword);

        var entry = _auditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().BeNull();
        entry.ActorRole.Should().Be(AuditActorRole.System);
        entry.Action.Should().Be(AuditAction.AccountLocked);
        entry.TargetType.Should().Be(AuditTargetType.Member);
        entry.TargetId.Should().Be(_member.Id.ToString());
        entry.Details.Should().Be("lockedUntil=2026-01-01T10:15:00.0000000+00:00");
    }

    [Fact]
    public async Task Given_FourFailures_When_FifthWrongPassword_Then_AuditEntryIsSavedByTheSameCommitAsTheLock()
    {
        await FailAsync(4);
        var auditEntriesAtCommit = -1;
        DateTimeOffset? lockedUntilAtCommit = null;
        _unitOfWork.OnCommit = () =>
        {
            auditEntriesAtCommit = _auditLog.Items.Count;
            lockedUntilAtCommit = _member.LockedUntil;
        };

        await LoginAsync(WrongPassword);

        auditEntriesAtCommit.Should().Be(1);
        lockedUntilAtCommit.Should().Be(Now.AddMinutes(15));
        _unitOfWork.SaveCount.Should().Be(5);
    }

    [Fact]
    public async Task Given_LockedAccount_When_LoggingInWithRightPassword_Then_AnswersInvalidCredentialsAndIssuesNoToken()
    {
        LockMember();

        var result = await LoginAsync(Password);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidCredentials);
        _hasher.VerifyCount.Should().Be(0);
        _tokens.LastMember.Should().BeNull();
        _tokens.RefreshTokenCount.Should().Be(0);
        _refreshTokens.Items.Should().BeEmpty();
        _members.UpdateCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
        _member.LockedUntil.Should().Be(Now.AddMinutes(15));
    }

    [Fact]
    public async Task Given_LockedAccountWithTwoFactor_When_LoggingInWithRightPassword_Then_NoChallengeAndNoEmail()
    {
        _member.SetTwoFactorEnabled(true);
        LockMember();

        var result = await LoginAsync(Password);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvalidCredentials);
        _twoFactor.Items.Should().BeEmpty();
        _emails.Items.Should().BeEmpty();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_LockedAccount_When_LoggingInWithWrongPassword_Then_NothingIsCountedSavedOrAudited()
    {
        LockMember();

        var result = await LoginAsync(WrongPassword);

        result.Error.Should().Be(InvalidCredentials);
        _member.FailedLoginCount.Should().Be(0);
        _member.LockedUntil.Should().Be(Now.AddMinutes(15));
        _members.UpdateCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_LockedAndSuspendedAccount_When_LoggingInWithRightPassword_Then_AnswersInvalidCredentialsNotSuspended()
    {
        _member.Suspend(AdminId, "Scam attempts", null, Now.AddHours(-1));
        LockMember();

        var result = await LoginAsync(Password);

        result.Error.Should().Be(InvalidCredentials);
    }

    [Fact]
    public async Task Given_LockOneSecondFromEnd_When_LoggingInWithRightPassword_Then_StillAnswersInvalidCredentials()
    {
        LockMember();
        _clock.Now = Now.AddMinutes(15).AddSeconds(-1);

        var result = await LoginAsync(Password);

        result.Error.Should().Be(InvalidCredentials);
        _refreshTokens.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_LockOver_When_LoggingInWithRightPassword_Then_SucceedsAndClearsTheLock()
    {
        LockMember();
        _clock.Now = Now.AddMinutes(15);

        var result = await LoginAsync(Password);

        result.IsSuccess.Should().BeTrue();
        result.Value.Token.Should().Be($"token-{_member.Id}");
        _member.LockedUntil.Should().BeNull();
        _member.FailedLoginCount.Should().Be(0);
        _members.UpdateCount.Should().Be(1);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ThreeFailures_When_LoggingInWithRightPassword_Then_SucceedsAndClearsFailures()
    {
        await FailAsync(3);

        var result = await LoginAsync(Password);

        result.IsSuccess.Should().BeTrue();
        result.Value.RefreshToken.Should().Be("refresh-1");
        _member.FailedLoginCount.Should().Be(0);
        _member.FirstFailedLoginAt.Should().BeNull();
        _members.UpdateCount.Should().Be(4);
        _unitOfWork.SaveCount.Should().Be(4);
    }

    [Fact]
    public async Task Given_FourFailuresThenSuccess_When_FailingFourMoreTimes_Then_AccountIsStillNotLocked()
    {
        await FailAsync(4);
        await LoginAsync(Password);

        await FailAsync(4);

        _member.FailedLoginCount.Should().Be(4);
        _member.LockedUntil.Should().BeNull();
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_TwoFailuresAndTwoFactor_When_LoggingInWithRightPassword_Then_ChallengeIsSentAndFailuresAreClearedInItsCommit()
    {
        _member.SetTwoFactorEnabled(true);
        await FailAsync(2);
        var failuresAtCommit = -1;
        _unitOfWork.OnCommit = () => failuresAtCommit = _member.FailedLoginCount;

        var result = await LoginAsync(Password);

        result.IsSuccess.Should().BeTrue();
        result.Value.RequiresTwoFactor.Should().BeTrue();
        failuresAtCommit.Should().Be(0);
        _member.FirstFailedLoginAt.Should().BeNull();
        _members.UpdateCount.Should().Be(3);
        _unitOfWork.SaveCount.Should().Be(3);
    }

    [Fact]
    public async Task Given_SuspendedAccountWithTwoFailures_When_LoggingInWithRightPassword_Then_StillGetsSuspensionErrorAndFailuresStay()
    {
        await FailAsync(2);
        _member.Suspend(AdminId, "Scam attempts", null, Now.AddHours(-1));

        var result = await LoginAsync(Password);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("Auth.AccountSuspended", "This account is suspended permanently.", ErrorType.Forbidden));
        _member.FailedLoginCount.Should().Be(2);
        _members.UpdateCount.Should().Be(2);
        _unitOfWork.SaveCount.Should().Be(2);
        _refreshTokens.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_UnknownEmail_When_FailingFiveTimes_Then_NothingIsTrackedSavedOrAudited()
    {
        await FailAsync(4, "ghost@campus.ro");

        var result = await LoginAsync(WrongPassword, "ghost@campus.ro");

        result.Error.Should().Be(InvalidCredentials);
        _member.FailedLoginCount.Should().Be(0);
        _members.UpdateCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
        _auditLog.Items.Should().BeEmpty();
        _hasher.VerifyCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_GoogleOnlyAccount_When_FailingFiveTimes_Then_NothingIsTrackedSavedOrAudited()
    {
        var google = Member.Create("Ion Pop", "ion@campus.ro", Now.AddDays(-30)).Value;
        _members.Items[google.Id] = google;
        await FailAsync(4, "ion@campus.ro");

        var result = await LoginAsync(WrongPassword, "ion@campus.ro");

        result.Error.Should().Be(InvalidCredentials);
        google.FailedLoginCount.Should().Be(0);
        google.FirstFailedLoginAt.Should().BeNull();
        google.LockedUntil.Should().BeNull();
        _members.UpdateCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_FourFailures_When_FifthComesWhenWindowOfFirstEnds_Then_NotLockedAndCountStartsAgain()
    {
        await FailAsync(4);
        _clock.Now = Now.AddMinutes(15);

        await LoginAsync(WrongPassword);

        _member.LockedUntil.Should().BeNull();
        _member.FailedLoginCount.Should().Be(1);
        _member.FirstFailedLoginAt.Should().Be(Now.AddMinutes(15));
        _auditLog.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CustomOptions_When_SecondWrongPassword_Then_LocksForConfiguredDuration()
    {
        var options = new LockoutOptions
        {
            MaxFailedAttempts = 2,
            FailureWindow = TimeSpan.FromMinutes(1),
            LockoutDuration = TimeSpan.FromMinutes(30),
        };
        var handler = BuildHandler(options);
        await handler.HandleAsync(new LoginCommand(Email, WrongPassword), CancellationToken.None);

        await handler.HandleAsync(new LoginCommand(Email, WrongPassword), CancellationToken.None);

        _member.LockedUntil.Should().Be(Now.AddMinutes(30));
        _auditLog.Items.Should().ContainSingle()
            .Which.Details.Should().Be("lockedUntil=2026-01-01T10:30:00.0000000+00:00");
    }
}
