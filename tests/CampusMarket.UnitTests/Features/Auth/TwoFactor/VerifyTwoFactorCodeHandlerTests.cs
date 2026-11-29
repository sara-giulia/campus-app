using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.TwoFactor;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Auth.TwoFactor;

public class VerifyTwoFactorCodeHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static VerifyTwoFactorCodeHandler BuildHandler(
        FakeTwoFactorChallengeRepository challenges,
        FakeMemberRepository members,
        FakeTokenService tokens,
        FakeRefreshTokenRepository refreshTokens,
        FakeUnitOfWork unitOfWork,
        MovableTimeProvider clock) =>
        new(challenges, members, tokens, refreshTokens, unitOfWork, clock);

    private static Member SeedMemberWithTwoFactor(FakeMemberRepository members)
    {
        var member = Member.Register("Ana", "ana@ubb.ro", new FakePasswordHasher().Hash("secret12"), Now).Value;
        member.SetTwoFactorEnabled(true);
        members.Items[member.Id] = member;
        return member;
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_BlankCode_When_Handling_Then_ReturnsInvalidCode(string code)
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var tokens = new FakeTokenService();
        var refreshTokens = new FakeRefreshTokenRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(challenges, members, tokens, refreshTokens, unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(Guid.NewGuid(), code), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidTwoFactorCode");
        result.Error.Message.Should().Be("The two-factor code is wrong.");
        challenges.UpdateCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownChallengeId_When_Handling_Then_ReturnsExpired()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(challenges, members, new FakeTokenService(), new FakeRefreshTokenRepository(), unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(Guid.NewGuid(), "123456"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        result.Error.Message.Should().Be("The two-factor code is no longer valid. Request a new one.");
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ExpiredChallenge_When_Handling_Then_ReturnsExpired()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMemberWithTwoFactor(members);
        var (challenge, plain) = TwoFactorChallenge.Create(member.Id, Now);
        challenges.Items[challenge.Id] = challenge;
        var clock = new MovableTimeProvider(Now.Add(TwoFactorChallenge.Lifetime));
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(challenges, members, new FakeTokenService(), new FakeRefreshTokenRepository(), unitOfWork, clock);

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(challenge.Id, plain), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        result.Error.Message.Should().Be("The two-factor code is no longer valid. Request a new one.");
        challenge.Attempts.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ConsumedChallenge_When_Handling_Then_ReturnsExpired()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMemberWithTwoFactor(members);
        var (challenge, plain) = TwoFactorChallenge.Create(member.Id, Now);
        challenge.TryConsume(plain, Now);
        challenges.Items[challenge.Id] = challenge;
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(challenges, members, new FakeTokenService(), new FakeRefreshTokenRepository(), unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(challenge.Id, plain), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_MaxAttemptsReached_When_Handling_Then_ReturnsExpiredAndDoesNotBump()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMemberWithTwoFactor(members);
        var (challenge, plain) = TwoFactorChallenge.Create(member.Id, Now);
        for (var i = 0; i < TwoFactorChallenge.MaxAttempts; i++)
            challenge.TryConsume("000000", Now);
        challenges.Items[challenge.Id] = challenge;
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(challenges, members, new FakeTokenService(), new FakeRefreshTokenRepository(), unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(challenge.Id, plain), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        challenge.Attempts.Should().Be(TwoFactorChallenge.MaxAttempts);
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_WrongCodeOnValidChallenge_When_Handling_Then_IncrementsAttemptsAndCommits()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMemberWithTwoFactor(members);
        var (challenge, plain) = TwoFactorChallenge.Create(member.Id, Now);
        var wrong = plain == "000000" ? "111111" : "000000";
        challenges.Items[challenge.Id] = challenge;
        var tokens = new FakeTokenService();
        var refreshTokens = new FakeRefreshTokenRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(challenges, members, tokens, refreshTokens, unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(challenge.Id, wrong), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidTwoFactorCode");
        result.Error.Message.Should().Be("The two-factor code is wrong.");
        challenge.Attempts.Should().Be(1);
        challenges.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
        tokens.LastMember.Should().BeNull();
        refreshTokens.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RightCode_When_Handling_Then_IssuesTokensAndStoresRefreshToken()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMemberWithTwoFactor(members);
        var (challenge, plain) = TwoFactorChallenge.Create(member.Id, Now);
        challenges.Items[challenge.Id] = challenge;
        var tokens = new FakeTokenService();
        var refreshTokens = new FakeRefreshTokenRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(challenges, members, tokens, refreshTokens, unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(challenge.Id, plain), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RequiresTwoFactor.Should().BeFalse();
        result.Value.ChallengeId.Should().BeNull();
        result.Value.Token.Should().Be($"token-{member.Id}");
        result.Value.ExpiresAt.Should().Be(FakeTokenService.ExpiresAt);
        result.Value.RefreshToken.Should().Be("refresh-1");
        challenge.ConsumedAt.Should().Be(Now);
        refreshTokens.Items.Should().ContainSingle();
        var stored = refreshTokens.Items.Values.Single();
        stored.MemberId.Should().Be(member.Id);
        stored.TokenHash.Should().Be(RefreshToken.Hash("refresh-1"));
        challenges.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_RightCodeButMemberMissing_When_Handling_Then_ReturnsExpired()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var (challenge, plain) = TwoFactorChallenge.Create(Guid.NewGuid(), Now);
        challenges.Items[challenge.Id] = challenge;
        var unitOfWork = new FakeUnitOfWork();
        var refreshTokens = new FakeRefreshTokenRepository();
        var handler = BuildHandler(challenges, members, new FakeTokenService(), refreshTokens, unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(challenge.Id, plain), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        refreshTokens.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_RightCodeButMemberSuspended_When_Handling_Then_ReturnsAccountSuspended()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMemberWithTwoFactor(members);
        member.Suspend(AdminId, "fraud", null, Now.AddHours(-1)).IsSuccess.Should().BeTrue();
        var (challenge, plain) = TwoFactorChallenge.Create(member.Id, Now);
        challenges.Items[challenge.Id] = challenge;
        var tokens = new FakeTokenService();
        var refreshTokens = new FakeRefreshTokenRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(challenges, members, tokens, refreshTokens, unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(challenge.Id, plain), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(Member.AccountSuspendedCode);
        refreshTokens.Items.Should().BeEmpty();
        tokens.LastMember.Should().BeNull();
    }
}
