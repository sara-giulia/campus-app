using CampusMarket.Api.Features.Offers;

namespace CampusMarket.UnitTests.Features.Offers;

// The one request body of MakeOffer and CounterOffer.
public class OfferAmountRequestTests
{
    private static readonly string[] AmountMessage = ["The amount must be greater than 0."];

    [Theory]
    [InlineData(0.01)]
    [InlineData(90)]
    public void Given_PositiveAmount_When_Validating_Then_ReturnsNoErrors(double amount)
    {
        var request = new OfferAmountRequest((decimal)amount);

        var errors = request.Validate();

        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-5)]
    public void Given_AmountNotPositive_When_Validating_Then_ReturnsAmountError(double amount)
    {
        var request = new OfferAmountRequest((decimal)amount);

        var errors = request.Validate();

        errors.Should().ContainSingle().Which.Key.Should().Be("amount");
        errors["amount"].Should().Equal(AmountMessage);
    }

    [Fact]
    public void Given_MissingAmount_When_Validating_Then_ReturnsAmountError()
    {
        var request = new OfferAmountRequest(null);

        var errors = request.Validate();

        errors.Should().ContainSingle().Which.Key.Should().Be("amount");
        errors["amount"].Should().Equal(AmountMessage);
    }
}
