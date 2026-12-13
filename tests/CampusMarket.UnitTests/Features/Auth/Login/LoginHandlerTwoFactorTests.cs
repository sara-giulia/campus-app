using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.Login;
using CampusMarket.Api.Features.Auth.TwoFactor;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Features.Auth.Login;

public class LoginHandlerTwoFactorTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static LoginHandler BuildHandler(
        FakeMemberRepository repository,
        FakePasswordHasher hasher,
        FakeTokenService tokenService,
        FakeRefreshTokenRepository refreshTokens,
        FakeTwoFactorChallengeRepository twoFactor,
        FakeEmailSender emails,
        FakeUnitOfWork unitOfWork) =>
        new(repository, hasher, tokenService, refreshTokens, twoFactor, emails, new FakeAuditLogRepository(), unitOfWork, new FixedTimeProvider(Now), Options.Create(new LockoutOptions()));

    [Fact]
    public async Task Given_MemberWithTwoFactorEnabled_When_Handling_Then_ReturnsRequiresTwoFactorWithChallengeId()
    {
        var hasher = new FakePasswordHasher();
        var member = Member.Register("Ana", "ana@ubb.ro", hasher.Hash("secret12"), Now).Value;
        member.SetTwoFactorEnabled(true);
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var tokenService = new FakeTokenService();
        var refreshTokens = new FakeRefreshTokenRepository();
        var twoFactor = new FakeTwoFactorChallengeRepository();
        var emails = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, hasher, tokenService, refreshTokens, twoFactor, emails, unitOfWork);

        var result = await handler.HandleAsync(new LoginCommand("ana@ubb.ro", "secret12"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RequiresTwoFactor.Should().BeTrue();
        result.Value.ChallengeId.Should().NotBeNull().And.NotBe(Guid.Empty);
        result.Value.Token.Should().BeNull();
        result.Value.ExpiresAt.Should().BeNull();
        result.Value.RefreshToken.Should().BeNull();
        twoFactor.Items.Should().ContainSingle();
        twoFactor.Items.Values.Single().Id.Should().Be(result.Value.ChallengeId!.Value);
        refreshTokens.Items.Should().BeEmpty();
        tokenService.LastMember.Should().BeNull();
        tokenService.RefreshTokenCount.Should().Be(0);
        unitOfWork.SaveCount.Should().Be(1);
        emails.Items.Should().ContainSingle();
        var email = emails.Items.Single();
        email.To.Should().Be("ana@ubb.ro");
        email.Subject.Should().Be(TwoFactorEmail.Subject);
        var storedChallenge = twoFactor.Items.Values.Single();
        storedChallenge.MemberId.Should().Be(member.Id);
        email.Body.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Given_MemberWithTwoFactorEnabled_When_Handling_Then_EmailBodyContainsThePlainCode()
    {
        var hasher = new FakePasswordHasher();
        var member = Member.Register("Ana", "ana@ubb.ro", hasher.Hash("secret12"), Now).Value;
        member.SetTwoFactorEnabled(true);
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var twoFactor = new FakeTwoFactorChallengeRepository();
        var emails = new FakeEmailSender();
        var handler = BuildHandler(repository, hasher, new FakeTokenService(), new FakeRefreshTokenRepository(), twoFactor, emails, new FakeUnitOfWork());

        await handler.HandleAsync(new LoginCommand("ana@ubb.ro", "secret12"), CancellationToken.None);

        var storedHash = twoFactor.Items.Values.Single().CodeHash;
        var body = emails.Items.Single().Body;
        var digits = new string(body.Where(char.IsDigit).ToArray());
        digits.Length.Should().BeGreaterThanOrEqualTo(TwoFactorChallenge.CodeLength);
        var found = false;
        for (var i = 0; i + TwoFactorChallenge.CodeLength <= digits.Length; i++)
        {
            var candidate = digits.Substring(i, TwoFactorChallenge.CodeLength);
            if (TwoFactorChallenge.Hash(candidate) == storedHash)
            {
                found = true;
                break;
            }
        }
        found.Should().BeTrue();
    }

    [Fact]
    public async Task Given_AdminMember_When_Handling_Then_ReturnsRequiresTwoFactorEvenWhenFlagOff()
    {
        var hasher = new FakePasswordHasher();
        var member = Member.Register("Root", "root@ubb.ro", hasher.Hash("secret12"), Now, MemberRole.Admin).Value;
        member.IsTwoFactorEnabled.Should().BeFalse();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var tokenService = new FakeTokenService();
        var refreshTokens = new FakeRefreshTokenRepository();
        var twoFactor = new FakeTwoFactorChallengeRepository();
        var emails = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, hasher, tokenService, refreshTokens, twoFactor, emails, unitOfWork);

        var result = await handler.HandleAsync(new LoginCommand("root@ubb.ro", "secret12"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RequiresTwoFactor.Should().BeTrue();
        result.Value.ChallengeId.Should().NotBeNull();
        result.Value.Token.Should().BeNull();
        result.Value.RefreshToken.Should().BeNull();
        twoFactor.Items.Should().ContainSingle();
        emails.Items.Should().ContainSingle();
        refreshTokens.Items.Should().BeEmpty();
        tokenService.LastMember.Should().BeNull();
        unitOfWork.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_MemberWithTwoFactorOff_When_Handling_Then_ReturnsTokensAndDoesNotCreateChallenge()
    {
        var hasher = new FakePasswordHasher();
        var member = Member.Register("Ada", "ada@ubb.ro", hasher.Hash("secret12"), Now).Value;
        member.IsTwoFactorEnabled.Should().BeFalse();
        var repository = new FakeMemberRepository();
        repository.Items[member.Id] = member;
        var tokenService = new FakeTokenService();
        var refreshTokens = new FakeRefreshTokenRepository();
        var twoFactor = new FakeTwoFactorChallengeRepository();
        var emails = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();
        var handler = BuildHandler(repository, hasher, tokenService, refreshTokens, twoFactor, emails, unitOfWork);

        var result = await handler.HandleAsync(new LoginCommand("ada@ubb.ro", "secret12"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.RequiresTwoFactor.Should().BeFalse();
        result.Value.ChallengeId.Should().BeNull();
        result.Value.Token.Should().Be($"token-{member.Id}");
        result.Value.RefreshToken.Should().Be("refresh-1");
        twoFactor.Items.Should().BeEmpty();
        emails.Items.Should().BeEmpty();
        refreshTokens.Items.Should().ContainSingle();
        unitOfWork.SaveCount.Should().Be(1);
    }
}
