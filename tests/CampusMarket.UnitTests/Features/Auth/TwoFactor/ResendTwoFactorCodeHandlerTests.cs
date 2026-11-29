using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Auth.TwoFactor;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Auth.TwoFactor;

public class ResendTwoFactorCodeHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    private static ResendTwoFactorCodeHandler BuildHandler(
        FakeTwoFactorChallengeRepository challenges,
        FakeMemberRepository members,
        FakeEmailSender emails,
        FakeUnitOfWork unitOfWork,
        MovableTimeProvider clock) =>
        new(challenges, members, emails, unitOfWork, clock);

    private static Member SeedMember(FakeMemberRepository members)
    {
        var member = Member.Register("Ana", "ana@ubb.ro", new FakePasswordHasher().Hash("secret12"), Now).Value;
        member.SetTwoFactorEnabled(true);
        members.Items[member.Id] = member;
        return member;
    }

    [Fact]
    public async Task Given_UnknownChallengeId_When_Handling_Then_ReturnsIdWithoutEmailOrCommit()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var emails = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();
        var id = Guid.NewGuid();
        var handler = BuildHandler(challenges, members, emails, unitOfWork, new MovableTimeProvider(Now));

        var result = await handler.HandleAsync(new ResendTwoFactorCodeCommand(id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(id);
        emails.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
        challenges.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ChallengeWithinCooldown_When_Handling_Then_ReturnsResendTooSoon()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var (challenge, _) = TwoFactorChallenge.Create(member.Id, Now);
        challenges.Items[challenge.Id] = challenge;
        var emails = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();
        var clock = new MovableTimeProvider(Now.Add(TwoFactorChallenge.ResendCooldown).AddSeconds(-1));
        var handler = BuildHandler(challenges, members, emails, unitOfWork, clock);

        var result = await handler.HandleAsync(new ResendTwoFactorCodeCommand(challenge.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.TwoFactorResendTooSoon");
        result.Error.Message.Should().Be("A new code can be requested only once per minute.");
        emails.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
        challenges.UpdateCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ConsumedChallenge_When_Handling_Then_ReturnsExpired()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var (challenge, plain) = TwoFactorChallenge.Create(member.Id, Now);
        challenge.TryConsume(plain, Now);
        challenges.Items[challenge.Id] = challenge;
        var emails = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();
        var clock = new MovableTimeProvider(Now.Add(TwoFactorChallenge.ResendCooldown));
        var handler = BuildHandler(challenges, members, emails, unitOfWork, clock);

        var result = await handler.HandleAsync(new ResendTwoFactorCodeCommand(challenge.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        result.Error.Message.Should().Be("The two-factor code is no longer valid. Request a new one.");
        emails.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ValidChallengeAfterCooldown_When_Handling_Then_ResetsHashAndSendsEmail()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var member = SeedMember(members);
        var (challenge, _) = TwoFactorChallenge.Create(member.Id, Now);
        challenge.TryConsume("000000", Now);
        var oldHash = challenge.CodeHash;
        challenges.Items[challenge.Id] = challenge;
        var emails = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();
        var resendAt = Now.Add(TwoFactorChallenge.ResendCooldown);
        var clock = new MovableTimeProvider(resendAt);
        var handler = BuildHandler(challenges, members, emails, unitOfWork, clock);

        var result = await handler.HandleAsync(new ResendTwoFactorCodeCommand(challenge.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(challenge.Id);
        challenge.CodeHash.Should().NotBe(oldHash);
        challenge.ExpiresAt.Should().Be(resendAt.Add(TwoFactorChallenge.Lifetime));
        challenge.Attempts.Should().Be(0);
        challenge.LastSentAt.Should().Be(resendAt);
        challenges.UpdateCount.Should().Be(1);
        unitOfWork.SaveCount.Should().Be(1);
        emails.Items.Should().ContainSingle();
        var email = emails.Items.Single();
        email.To.Should().Be(member.Email.Value);
        email.Subject.Should().Be(TwoFactorEmail.Subject);
        var digits = new string(email.Body.Where(char.IsDigit).ToArray());
        var found = false;
        for (var i = 0; i + TwoFactorChallenge.CodeLength <= digits.Length; i++)
        {
            var candidate = digits.Substring(i, TwoFactorChallenge.CodeLength);
            if (TwoFactorChallenge.Hash(candidate) == challenge.CodeHash)
            {
                found = true;
                break;
            }
        }
        found.Should().BeTrue();
    }

    [Fact]
    public async Task Given_ValidChallengeButMemberMissing_When_Handling_Then_ReturnsIdWithoutEmailOrCommit()
    {
        var challenges = new FakeTwoFactorChallengeRepository();
        var members = new FakeMemberRepository();
        var (challenge, _) = TwoFactorChallenge.Create(Guid.NewGuid(), Now);
        challenges.Items[challenge.Id] = challenge;
        var emails = new FakeEmailSender();
        var unitOfWork = new FakeUnitOfWork();
        var clock = new MovableTimeProvider(Now.Add(TwoFactorChallenge.ResendCooldown));
        var handler = BuildHandler(challenges, members, emails, unitOfWork, clock);

        var result = await handler.HandleAsync(new ResendTwoFactorCodeCommand(challenge.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(challenge.Id);
        emails.Items.Should().BeEmpty();
        unitOfWork.SaveCount.Should().Be(0);
    }
}
