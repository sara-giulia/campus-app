using System.Text.RegularExpressions;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.UnitTests.Domain.Members;

public partial class TwoFactorChallengeTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid MemberId = new("11111111-1111-1111-1111-111111111111");

    [GeneratedRegex(@"^\d{6}$")]
    private static partial Regex SixDigitRegex();

    [Fact]
    public void Given_ValidMember_When_Creating_Then_SetsAllFields()
    {
        var (challenge, plain) = TwoFactorChallenge.Create(MemberId, Now);

        challenge.Id.Should().NotBe(Guid.Empty);
        challenge.MemberId.Should().Be(MemberId);
        challenge.CreatedAt.Should().Be(Now);
        challenge.ExpiresAt.Should().Be(Now.Add(TwoFactorChallenge.Lifetime));
        challenge.LastSentAt.Should().Be(Now);
        challenge.Attempts.Should().Be(0);
        challenge.ConsumedAt.Should().BeNull();
        challenge.CodeHash.Should().Be(TwoFactorChallenge.Hash(plain));
        plain.Length.Should().Be(TwoFactorChallenge.CodeLength);
        SixDigitRegex().IsMatch(plain).Should().BeTrue();
    }

    [Fact]
    public void Given_PlainCode_When_HashingTwice_Then_HashesMatch()
    {
        var (challenge, plain) = TwoFactorChallenge.Create(MemberId, Now);

        challenge.CodeHash.Should().Be(TwoFactorChallenge.Hash(plain));
    }

    [Fact]
    public void Given_ValidChallenge_When_CheckingIsValidJustBeforeExpiry_Then_ReturnsTrue()
    {
        var (challenge, _) = TwoFactorChallenge.Create(MemberId, Now);

        challenge.IsValid(Now.Add(TwoFactorChallenge.Lifetime).AddSeconds(-1)).Should().BeTrue();
    }

    [Fact]
    public void Given_ValidChallenge_When_CheckingIsValidAtExpiry_Then_ReturnsFalse()
    {
        var (challenge, _) = TwoFactorChallenge.Create(MemberId, Now);

        challenge.IsValid(Now.Add(TwoFactorChallenge.Lifetime)).Should().BeFalse();
    }

    [Fact]
    public void Given_ValidChallenge_When_CheckingIsValidAfterExpiry_Then_ReturnsFalse()
    {
        var (challenge, _) = TwoFactorChallenge.Create(MemberId, Now);

        challenge.IsValid(Now.Add(TwoFactorChallenge.Lifetime).AddSeconds(1)).Should().BeFalse();
    }

    [Fact]
    public void Given_ChallengeAtMaxAttempts_When_CheckingIsValid_Then_ReturnsFalse()
    {
        var (challenge, _) = TwoFactorChallenge.Create(MemberId, Now);
        for (var i = 0; i < TwoFactorChallenge.MaxAttempts; i++)
            challenge.TryConsume("000000", Now);

        challenge.IsValid(Now).Should().BeFalse();
        challenge.Attempts.Should().Be(TwoFactorChallenge.MaxAttempts);
    }

    [Fact]
    public void Given_ValidChallenge_When_ConsumingRightCode_Then_ReturnsTrueAndSetsConsumedAt()
    {
        var (challenge, plain) = TwoFactorChallenge.Create(MemberId, Now);

        var result = challenge.TryConsume(plain, Now);

        result.Should().BeTrue();
        challenge.ConsumedAt.Should().Be(Now);
        challenge.Attempts.Should().Be(0);
    }

    [Fact]
    public void Given_ConsumedChallenge_When_ConsumingRightCodeAgain_Then_ReturnsFalseAndAttemptsUnchanged()
    {
        var (challenge, plain) = TwoFactorChallenge.Create(MemberId, Now);
        challenge.TryConsume(plain, Now);

        var result = challenge.TryConsume(plain, Now);

        result.Should().BeFalse();
        challenge.Attempts.Should().Be(0);
        challenge.ConsumedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_ValidChallenge_When_ConsumingWrongCode_Then_ReturnsFalseAndIncrementsAttempts()
    {
        var (challenge, _) = TwoFactorChallenge.Create(MemberId, Now);

        var result = challenge.TryConsume("000000", Now);

        result.Should().BeFalse();
        challenge.Attempts.Should().Be(1);
        challenge.ConsumedAt.Should().BeNull();
    }

    [Fact]
    public void Given_WrongCodeOfSameLength_When_Consuming_Then_UsesConstantTimeComparison()
    {
        var (challenge, plain) = TwoFactorChallenge.Create(MemberId, Now);
        var wrong = plain == "000000" ? "111111" : "000000";

        var result = challenge.TryConsume(wrong, Now);

        result.Should().BeFalse();
        challenge.Attempts.Should().Be(1);
    }

    [Fact]
    public void Given_MaxAttemptsWrongTries_When_SendingRightCode_Then_ReturnsFalse()
    {
        var (challenge, plain) = TwoFactorChallenge.Create(MemberId, Now);
        for (var i = 0; i < TwoFactorChallenge.MaxAttempts; i++)
            challenge.TryConsume("000000", Now);

        var result = challenge.TryConsume(plain, Now);

        result.Should().BeFalse();
        challenge.ConsumedAt.Should().BeNull();
    }

    [Fact]
    public void Given_ValidChallenge_When_ResendingBeforeCooldown_Then_ReturnsResendTooSoon()
    {
        var (challenge, _) = TwoFactorChallenge.Create(MemberId, Now);
        var hashBefore = challenge.CodeHash;

        var result = challenge.Resend(Now.Add(TwoFactorChallenge.ResendCooldown).AddSeconds(-1));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.TwoFactorResendTooSoon");
        result.Error.Message.Should().Be("A new code can be requested only once per minute.");
        challenge.CodeHash.Should().Be(hashBefore);
    }

    [Fact]
    public void Given_ConsumedChallenge_When_Resending_Then_ReturnsExpired()
    {
        var (challenge, plain) = TwoFactorChallenge.Create(MemberId, Now);
        challenge.TryConsume(plain, Now);

        var result = challenge.Resend(Now.Add(TwoFactorChallenge.ResendCooldown));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.TwoFactorChallengeExpired");
        result.Error.Message.Should().Be("The two-factor code is no longer valid. Request a new one.");
    }

    [Fact]
    public void Given_ValidChallenge_When_ResendingAfterCooldown_Then_ResetsHashExpiryAttemptsAndLastSent()
    {
        var (challenge, _) = TwoFactorChallenge.Create(MemberId, Now);
        challenge.TryConsume("000000", Now);
        var oldHash = challenge.CodeHash;
        var resendAt = Now.Add(TwoFactorChallenge.ResendCooldown);

        var result = challenge.Resend(resendAt);

        result.IsSuccess.Should().BeTrue();
        challenge.CodeHash.Should().Be(TwoFactorChallenge.Hash(result.Value));
        challenge.CodeHash.Should().NotBe(oldHash);
        challenge.ExpiresAt.Should().Be(resendAt.Add(TwoFactorChallenge.Lifetime));
        challenge.Attempts.Should().Be(0);
        challenge.LastSentAt.Should().Be(resendAt);
    }

    // The code is random: a code below 100000 only shows the zero padding, so 200 codes are created
    // (the chance that none of them is below 100000 is 0.9^200, about 7e-10).
    [Fact]
    public void Given_ManyChallenges_When_Creating_Then_EveryCodeIsZeroPaddedToSixDigits()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => TwoFactorChallenge.Create(MemberId, Now).PlainCode).ToList();

        codes.Should().OnlyContain(code => code.Length == TwoFactorChallenge.CodeLength);
    }
}
