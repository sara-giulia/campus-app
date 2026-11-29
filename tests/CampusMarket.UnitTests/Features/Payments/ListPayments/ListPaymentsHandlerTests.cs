using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Features.Payments.ListPayments;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Payments.ListPayments;

public class ListPaymentsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ListingId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MemberId = new("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Given_NoPayments_When_Listing_Then_ReturnsEmptyResponse()
    {
        var payments = new FakePaymentRepository();
        var handler = new ListPaymentsHandler(payments);

        var result = await handler.HandleAsync(new ListPaymentsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.Count.Should().Be(0);
    }

    [Fact]
    public async Task Given_TwoPayments_When_Listing_Then_ReturnsAllFieldsOrderedNewestFirst()
    {
        var older = Payment.Create(ListingId, MemberId, "cs_test_older", 1000, "ron", Now.AddHours(-1)).Value;
        var newer = Payment.Create(ListingId, MemberId, "cs_test_newer", 2000, "ron", Now).Value;
        newer.MarkSucceeded(Now.AddMinutes(1));
        var payments = new FakePaymentRepository();
        payments.Items.Add(older);
        payments.Items.Add(newer);
        var handler = new ListPaymentsHandler(payments);

        var result = await handler.HandleAsync(new ListPaymentsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Count.Should().Be(2);
        result.Value.Items.Select(i => i.Id).Should().Equal(newer.Id, older.Id);
        result.Value.Items[0].ListingId.Should().Be(ListingId);
        result.Value.Items[0].MemberId.Should().Be(MemberId);
        result.Value.Items[0].SessionId.Should().Be("cs_test_newer");
        result.Value.Items[0].AmountMinor.Should().Be(2000);
        result.Value.Items[0].Currency.Should().Be("ron");
        result.Value.Items[0].Status.Should().Be(PaymentStatus.Succeeded);
        result.Value.Items[0].CreatedAt.Should().Be(Now);
        result.Value.Items[0].CompletedAt.Should().Be(Now.AddMinutes(1));
        result.Value.Items[1].Status.Should().Be(PaymentStatus.Pending);
        result.Value.Items[1].CompletedAt.Should().BeNull();
    }
}
