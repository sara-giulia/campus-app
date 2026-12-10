using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.ResetPassword;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Auth.ResetPassword;

public class ResetPasswordHandlerLockoutTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private const string ValidPassword = "NewSecret12";

    private readonly Member _member = Member.Register("Ada", "ada@student.ro", "hashed:old", Now.AddDays(-30)).Value;
    private readonly FakePasswordResetTokenRepository _tokens = new();
    private readonly FakeMemberRepository _members = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly string _plainToken;

    public ResetPasswordHandlerLockoutTests()
    {
        var (token, plain) = PasswordResetToken.Create(_member.Id, Now);
        _tokens.Items[token.Id] = token;
        _members.Items[_member.Id] = _member;
        _plainToken = plain;
    }

    private Task<Result<Guid>> ResetAsync(string newPassword, string confirmation) =>
        new ResetPasswordHandler(
                _tokens, _members, new FakeRefreshTokenRepository(), new FakeAuditLogRepository(), _unitOfWork,
                new FakePasswordHasher(), new FakeEmailSender(), new FixedTimeProvider(Now))
            .HandleAsync(new ResetPasswordCommand(_plainToken, newPassword, confirmation), CancellationToken.None);

    [Fact]
    public async Task Given_LockedMember_When_ResettingPassword_Then_LockEndsAndIsSaved()
    {
        _member.RecordFailedLogin(Now.AddMinutes(-1), 1, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15));
        DateTimeOffset? lockedUntilAtCommit = Now;
        _unitOfWork.OnCommit = () => lockedUntilAtCommit = _member.LockedUntil;

        var result = await ResetAsync(ValidPassword, ValidPassword);

        result.IsSuccess.Should().BeTrue();
        _member.LockedUntil.Should().BeNull();
        _member.IsLockedOut(Now).Should().BeFalse();
        lockedUntilAtCommit.Should().BeNull();
        _members.UpdateCount.Should().Be(1);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_MemberWithFailures_When_ResettingPassword_Then_FailuresAreForgotten()
    {
        _member.RecordFailedLogin(Now.AddMinutes(-2), 5, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15));
        _member.RecordFailedLogin(Now.AddMinutes(-1), 5, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15));

        var result = await ResetAsync(ValidPassword, ValidPassword);

        result.IsSuccess.Should().BeTrue();
        _member.FailedLoginCount.Should().Be(0);
        _member.FirstFailedLoginAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_LockedMember_When_ResetFailsWithMismatchedConfirmation_Then_LockStays()
    {
        _member.RecordFailedLogin(Now.AddMinutes(-1), 1, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15));

        var result = await ResetAsync(ValidPassword, "Different12");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.PasswordsDoNotMatch");
        _member.LockedUntil.Should().Be(Now.AddMinutes(14));
        _unitOfWork.SaveCount.Should().Be(0);
    }
}
