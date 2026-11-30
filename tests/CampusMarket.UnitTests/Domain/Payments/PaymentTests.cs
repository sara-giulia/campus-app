using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Payments;

namespace CampusMarket.UnitTests.Domain.Payments;

public class PaymentTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ListingId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MemberId = new("22222222-2222-2222-2222-222222222222");
    private const string SessionId = "cs_test_123";
    private const long AmountMinor = 1000L;
    private const string Currency = "ron";

    [Fact]
    public void Given_ValidData_When_Creating_Then_ReturnsPendingPaymentWithAllFields()
    {
        var result = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, Currency, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.ListingId.Should().Be(ListingId);
        result.Value.MemberId.Should().Be(MemberId);
        result.Value.SessionId.Should().Be(SessionId);
        result.Value.AmountMinor.Should().Be(AmountMinor);
        result.Value.Currency.Should().Be(Currency);
        result.Value.Status.Should().Be(PaymentStatus.Pending);
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.CompletedAt.Should().BeNull();
    }

    [Fact]
    public void Given_SessionIdWithSpaces_When_Creating_Then_TrimsIt()
    {
        var result = Payment.Create(ListingId, MemberId, "  cs_test_abc  ", AmountMinor, Currency, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.SessionId.Should().Be("cs_test_abc");
    }

    [Fact]
    public void Given_CurrencyInUpperCase_When_Creating_Then_StoresLowerCase()
    {
        var result = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, "RON", Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Currency.Should().Be("ron");
    }

    [Fact]
    public void Given_EmptyListingId_When_Creating_Then_ReturnsValidationError()
    {
        var result = Payment.Create(Guid.Empty, MemberId, SessionId, AmountMinor, Currency, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Payment.ListingEmpty");
        result.Error.Message.Should().Be("Listing id must not be empty.");
    }

    [Fact]
    public void Given_EmptyMemberId_When_Creating_Then_ReturnsValidationError()
    {
        var result = Payment.Create(ListingId, Guid.Empty, SessionId, AmountMinor, Currency, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Payment.MemberEmpty");
        result.Error.Message.Should().Be("Member id must not be empty.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptySessionId_When_Creating_Then_ReturnsValidationError(string? sessionId)
    {
        var result = Payment.Create(ListingId, MemberId, sessionId!, AmountMinor, Currency, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Payment.SessionEmpty");
        result.Error.Message.Should().Be("Session id must not be empty.");
    }

    [Fact]
    public void Given_SessionIdTooLong_When_Creating_Then_ReturnsValidationError()
    {
        var sessionId = new string('a', Payment.MaxSessionIdLength + 1);

        var result = Payment.Create(ListingId, MemberId, sessionId, AmountMinor, Currency, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Payment.SessionTooLong");
        result.Error.Message.Should().Be($"Session id must have at most {Payment.MaxSessionIdLength} characters.");
    }

    [Fact]
    public void Given_SessionIdAtMaxLength_When_Creating_Then_Succeeds()
    {
        var sessionId = new string('a', Payment.MaxSessionIdLength);

        var result = Payment.Create(ListingId, MemberId, sessionId, AmountMinor, Currency, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.SessionId.Should().Be(sessionId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-1000)]
    public void Given_NonPositiveAmount_When_Creating_Then_ReturnsValidationError(long amount)
    {
        var result = Payment.Create(ListingId, MemberId, SessionId, amount, Currency, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Payment.AmountInvalid");
        result.Error.Message.Should().Be("Amount must be greater than zero.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ro")]
    [InlineData("euro")]
    public void Given_InvalidCurrency_When_Creating_Then_ReturnsValidationError(string? currency)
    {
        var result = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, currency!, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Payment.CurrencyInvalid");
        result.Error.Message.Should().Be($"Currency must be a {Payment.MaxCurrencyLength}-letter ISO code.");
    }

    [Fact]
    public void Given_TwoPayments_When_Creating_Then_HaveDifferentIds()
    {
        var first = Payment.Create(ListingId, MemberId, "cs_test_1", AmountMinor, Currency, Now);
        var second = Payment.Create(ListingId, MemberId, "cs_test_2", AmountMinor, Currency, Now);

        first.Value.Id.Should().NotBe(second.Value.Id);
    }

    [Fact]
    public void Given_PendingPayment_When_MarkingSucceeded_Then_ReturnsTrueAndUpdatesStatus()
    {
        var payment = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, Currency, Now).Value;
        var completedAt = Now.AddMinutes(5);

        var marked = payment.MarkSucceeded(completedAt);

        marked.Should().BeTrue();
        payment.Status.Should().Be(PaymentStatus.Succeeded);
        payment.CompletedAt.Should().Be(completedAt);
    }

    [Fact]
    public void Given_SucceededPayment_When_MarkingSucceededAgain_Then_ReturnsFalseAndKeepsFirstCompletedAt()
    {
        var payment = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, Currency, Now).Value;
        var firstCompletedAt = Now.AddMinutes(5);
        payment.MarkSucceeded(firstCompletedAt);

        var marked = payment.MarkSucceeded(Now.AddMinutes(10));

        marked.Should().BeFalse();
        payment.Status.Should().Be(PaymentStatus.Succeeded);
        payment.CompletedAt.Should().Be(firstCompletedAt);
    }

    [Fact]
    public void Given_FailedPayment_When_MarkingSucceeded_Then_ReturnsFalseAndKeepsStatusFailed()
    {
        var payment = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, Currency, Now).Value;
        payment.MarkFailed(Now.AddMinutes(1));

        var marked = payment.MarkSucceeded(Now.AddMinutes(5));

        marked.Should().BeFalse();
        payment.Status.Should().Be(PaymentStatus.Failed);
    }

    [Fact]
    public void Given_PendingPayment_When_MarkingFailed_Then_ReturnsTrueAndUpdatesStatus()
    {
        var payment = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, Currency, Now).Value;
        var completedAt = Now.AddMinutes(5);

        var marked = payment.MarkFailed(completedAt);

        marked.Should().BeTrue();
        payment.Status.Should().Be(PaymentStatus.Failed);
        payment.CompletedAt.Should().Be(completedAt);
    }

    [Fact]
    public void Given_SucceededPayment_When_MarkingFailed_Then_ReturnsFalseAndKeepsStatusSucceeded()
    {
        var payment = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, Currency, Now).Value;
        payment.MarkSucceeded(Now.AddMinutes(1));

        var marked = payment.MarkFailed(Now.AddMinutes(5));

        marked.Should().BeFalse();
        payment.Status.Should().Be(PaymentStatus.Succeeded);
    }

    [Fact]
    public void Given_FailedPayment_When_MarkingFailedAgain_Then_ReturnsFalseAndKeepsFirstCompletedAt()
    {
        var payment = Payment.Create(ListingId, MemberId, SessionId, AmountMinor, Currency, Now).Value;
        var firstCompletedAt = Now.AddMinutes(1);
        payment.MarkFailed(firstCompletedAt);

        var marked = payment.MarkFailed(Now.AddMinutes(5));

        marked.Should().BeFalse();
        payment.Status.Should().Be(PaymentStatus.Failed);
        payment.CompletedAt.Should().Be(firstCompletedAt);
    }
}
