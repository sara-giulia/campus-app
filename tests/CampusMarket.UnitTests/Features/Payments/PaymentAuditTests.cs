using System.Globalization;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Features.Payments;

namespace CampusMarket.UnitTests.Features.Payments;

public class PaymentAuditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ListingId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SellerId = new("22222222-2222-2222-2222-222222222222");

    private static Payment BuildPayment(long amountMinor = 1000) =>
        Payment.Create(ListingId, SellerId, "cs_test_secret_session", amountMinor, "RON", Now).Value;

    [Fact]
    public void Given_PaymentWithoutExtra_When_BuildingDetails_Then_ReturnsListingAmountAndCurrency()
    {
        var details = PaymentAudit.Details(BuildPayment());

        details.Should().Be("listing=11111111-1111-1111-1111-111111111111; amountMinor=1000; currency=ron");
    }

    [Fact]
    public void Given_PaymentWithExtra_When_BuildingDetails_Then_AppendsTheExtraAfterASeparator()
    {
        var details = PaymentAudit.Details(BuildPayment(), "reason=Listing.NotActive");

        details.Should().Be(
            "listing=11111111-1111-1111-1111-111111111111; amountMinor=1000; currency=ron; reason=Listing.NotActive");
    }

    [Fact]
    public void Given_AnyPayment_When_BuildingDetails_Then_NeverContainsTheStripeSessionId()
    {
        var details = PaymentAudit.Details(BuildPayment(), "extra=1");

        details.Should().NotContain("cs_test_secret_session");
    }

    [Fact]
    public void Given_LargeAmountUnderRomanianCulture_When_BuildingDetails_Then_WritesTheAmountWithoutSeparators()
    {
        using var _ = new CultureScope("ro-RO");

        var details = PaymentAudit.Details(BuildPayment(1234567));

        details.Should().Be("listing=11111111-1111-1111-1111-111111111111; amountMinor=1234567; currency=ron");
    }

    private sealed class CultureScope : IDisposable
    {
        private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
        private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

        public CultureScope(string name)
        {
            CultureInfo.CurrentCulture = new CultureInfo(name);
            CultureInfo.CurrentUICulture = new CultureInfo(name);
        }

        public void Dispose()
        {
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.CurrentUICulture = _uiCulture;
        }
    }
}
