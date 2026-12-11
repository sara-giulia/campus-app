using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Refresh;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Auth.Refresh;

public class RefreshHandlerReuseTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RotatedAt = Now.AddMinutes(-10);
    private const string OldToken = "old-refresh-token";

    private readonly Guid _memberId = Guid.NewGuid();
    private readonly FakeRefreshTokenRepository _refreshTokens = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly RefreshHandler _handler;

    public RefreshHandlerReuseTests()
    {
        _handler = new RefreshHandler(
            _refreshTokens, new FakeMemberRepository(), new FakeTokenService(), _unitOfWork, new FixedTimeProvider(Now));
    }

    private RefreshToken Add(Guid memberId, string token, DateTimeOffset createdAt, DateTimeOffset? revokedAt = null)
    {
        var refreshToken = RefreshToken.Create(memberId, token, createdAt);
        if (revokedAt is { } at)
            refreshToken.Revoke(at);

        _refreshTokens.Add(refreshToken);
        return refreshToken;
    }

    private async Task AssertInvalidAsync()
    {
        var result = await _handler.HandleAsync(new RefreshCommand(OldToken), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(RefreshToken.Invalid);
    }

    // Expired (8 days old) rotated tokens count too: the session that replaced them can still be alive.
    [Theory]
    [InlineData(-1)]
    [InlineData(-8)]
    public async Task Given_RotatedToken_When_PresentedAgain_Then_RevokesEveryActiveSessionOfTheMember(int createdDaysAgo)
    {
        Add(_memberId, OldToken, Now.AddDays(createdDaysAgo), RotatedAt);
        var replacement = Add(_memberId, "replacement", RotatedAt);
        var otherDevice = Add(_memberId, "other-device", Now.AddDays(-2));
        var otherMember = Add(Guid.NewGuid(), "other-member", Now.AddDays(-2));

        await AssertInvalidAsync();

        replacement.RevokedAt.Should().Be(Now);
        otherDevice.RevokedAt.Should().Be(Now);
        otherMember.RevokedAt.Should().BeNull();
        _refreshTokens.UpdateCount.Should().Be(2);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    // Revoked without a replacement (logout, password change, suspension): a token of another member
    // created at that instant is not a replacement.
    [Fact]
    public async Task Given_TokenRevokedWithoutReplacement_When_Presented_Then_KeepsTheOtherSessions()
    {
        Add(_memberId, OldToken, Now.AddDays(-1), RotatedAt);
        var otherDevice = Add(_memberId, "other-device", Now.AddDays(-2));
        Add(Guid.NewGuid(), "other-member", RotatedAt);

        await AssertInvalidAsync();

        otherDevice.RevokedAt.Should().BeNull();
        _refreshTokens.UpdateCount.Should().Be(0);
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ExpiredTokenNeverRevoked_When_Presented_Then_KeepsTheOtherSessions()
    {
        Add(_memberId, OldToken, Now.AddDays(-8));
        var otherDevice = Add(_memberId, "other-device", Now.AddDays(-2));

        await AssertInvalidAsync();

        otherDevice.RevokedAt.Should().BeNull();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    // Grace window: a rotated token presented again less than ReuseGracePeriod after the rotation (lost
    // response, second tab, retry) gets the 401 and nothing else.
    [Fact]
    public async Task Given_TokenRotatedJustBeforeTheGracePeriodEnds_When_PresentedAgain_Then_KeepsTheSessions()
    {
        var rotatedAt = Now - RefreshToken.ReuseGracePeriod + TimeSpan.FromTicks(1);
        Add(_memberId, OldToken, Now.AddDays(-1), rotatedAt);
        var replacement = Add(_memberId, "replacement", rotatedAt);
        var otherDevice = Add(_memberId, "other-device", Now.AddDays(-2));

        await AssertInvalidAsync();

        replacement.RevokedAt.Should().BeNull();
        otherDevice.RevokedAt.Should().BeNull();
        _unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_TokenRotatedExactlyTheGracePeriodAgo_When_PresentedAgain_Then_RevokesEverySession()
    {
        var rotatedAt = Now - RefreshToken.ReuseGracePeriod;
        Add(_memberId, OldToken, Now.AddDays(-1), rotatedAt);
        var replacement = Add(_memberId, "replacement", rotatedAt);
        var otherDevice = Add(_memberId, "other-device", Now.AddDays(-2));

        await AssertInvalidAsync();

        replacement.RevokedAt.Should().Be(Now);
        otherDevice.RevokedAt.Should().Be(Now);
        _unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public void ReuseGracePeriod_Is30Seconds() =>
        RefreshToken.ReuseGracePeriod.Should().Be(TimeSpan.FromSeconds(30));
}
