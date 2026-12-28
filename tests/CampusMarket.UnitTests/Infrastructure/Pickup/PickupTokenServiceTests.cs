using CampusMarket.Api.Common.Pickup;
using CampusMarket.Api.Infrastructure.Pickup;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Pickup;

public class PickupTokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ListingId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ReservationId = new("22222222-2222-2222-2222-222222222222");

    private static PickupTokenService Build(PickupTokenOptions? opts = null) =>
        new(Options.Create(opts ?? new PickupTokenOptions
        {
            Secret = "unit-test-pickup-secret-that-is-long-enough-32",
            LifetimeMinutes = 15
        }));

    [Fact]
    public void Given_ValidIssuedToken_When_VerifiedBeforeExpiration_Then_ReturnsOriginalIds()
    {
        var service = Build();
        var issued = service.Issue(ListingId, ReservationId, Now);

        var verification = service.Verify(issued.Token, Now.AddMinutes(1));

        verification.IsValid.Should().BeTrue();
        verification.ListingId.Should().Be(ListingId);
        verification.ReservationId.Should().Be(ReservationId);
        verification.FailureCode.Should().BeNull();
        issued.ExpiresAt.Should().Be(Now.AddMinutes(15));
    }

    [Fact]
    public void Given_IssuedToken_When_VerifiedAtOrAfterExpiration_Then_FailsWithExpiredCode()
    {
        var service = Build();
        var issued = service.Issue(ListingId, ReservationId, Now);

        var verification = service.Verify(issued.Token, issued.ExpiresAt);

        verification.IsValid.Should().BeFalse();
        verification.FailureCode.Should().Be("PickupToken.Expired");
        verification.ListingId.Should().Be(ListingId);
        verification.ReservationId.Should().Be(ReservationId);
    }

    [Fact]
    public void Given_TokenSignedWithOtherSecret_When_Verified_Then_FailsWithInvalidSignature()
    {
        var signer = Build(new PickupTokenOptions { Secret = new string('a', 40), LifetimeMinutes = 15 });
        var otherKey = Build(new PickupTokenOptions { Secret = new string('b', 40), LifetimeMinutes = 15 });
        var issued = signer.Issue(ListingId, ReservationId, Now);

        var verification = otherKey.Verify(issued.Token, Now.AddMinutes(1));

        verification.IsValid.Should().BeFalse();
        verification.FailureCode.Should().Be("PickupToken.InvalidSignature");
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("only.three.parts")]
    [InlineData("not-a-guid.22222222222222222222222222222222.1800000000.signature")]
    [InlineData("11111111111111111111111111111111.not-a-guid.1800000000.signature")]
    [InlineData("11111111111111111111111111111111.22222222222222222222222222222222.not-a-number.signature")]
    public void Given_MalformedToken_When_Verified_Then_FailsWithInvalidFormat(string? token)
    {
        var service = Build();

        var verification = service.Verify(token!, Now);

        verification.IsValid.Should().BeFalse();
        verification.FailureCode.Should().Be("PickupToken.InvalidFormat");
        verification.ListingId.Should().BeNull();
        verification.ReservationId.Should().BeNull();
    }

    [Fact]
    public void Given_SignatureWithIllegalBase64Chars_When_Verified_Then_FailsWithInvalidFormat()
    {
        var service = Build();
        var verification = service.Verify("11111111111111111111111111111111.22222222222222222222222222222222.1800000000.!!!invalid-base64!!!", Now);

        verification.IsValid.Should().BeFalse();
        verification.FailureCode.Should().Be("PickupToken.InvalidFormat");
    }

    [Fact]
    public void Given_SignatureWithLengthRequiringTwoPadChars_When_Verified_Then_FailsWithInvalidSignature()
    {
        // 22 base64url chars (length % 4 == 2) exercise the two-pad branch of Base64UrlDecode.
        // Real HMAC-SHA256 signatures are 32 bytes (43 chars, one-pad branch), so the two-pad branch is
        // otherwise never hit by a signature the service itself issued. Decodes to 16 bytes; FixedTimeEquals
        // with the 32-byte expected value returns false, so the verification fails with InvalidSignature.
        var service = Build();
        var token = "11111111111111111111111111111111.22222222222222222222222222222222.1800000000.AAAAAAAAAAAAAAAAAAAAAA";

        var verification = service.Verify(token, Now);

        verification.IsValid.Should().BeFalse();
        verification.FailureCode.Should().Be("PickupToken.InvalidSignature");
    }

    [Fact]
    public void Given_SameInputsAtTheSameMoment_When_Signed_Then_ProducesTheSameToken()
    {
        var service = Build();

        var first = service.Issue(ListingId, ReservationId, Now);
        var second = service.Issue(ListingId, ReservationId, Now);

        first.Token.Should().Be(second.Token);
    }
}
