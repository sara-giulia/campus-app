using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.UnitTests.Domain.Listings;

public class CustomPickupTests
{
    [Fact]
    public void Given_ValidData_When_Creating_Then_ReturnsCustomPickupWithTrimmedLabel()
    {
        var result = CustomPickup.Create(47.1585, 27.6014, "  Kaufland Marasti  ");

        result.IsSuccess.Should().BeTrue();
        result.Value.Latitude.Should().Be(47.1585);
        result.Value.Longitude.Should().Be(27.6014);
        result.Value.Label.Should().Be("Kaufland Marasti");
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-90.0001)]
    [InlineData(90.0001)]
    public void Given_InvalidLatitude_When_Creating_Then_ReturnsLatitudeInvalid(double latitude)
    {
        var result = CustomPickup.Create(latitude, 27.6014, "Label");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CustomPickup.LatitudeInvalid");
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-180.0001)]
    [InlineData(180.0001)]
    public void Given_InvalidLongitude_When_Creating_Then_ReturnsLongitudeInvalid(double longitude)
    {
        var result = CustomPickup.Create(47.1585, longitude, "Label");

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CustomPickup.LongitudeInvalid");
    }

    [Theory]
    [InlineData(-90)]
    [InlineData(90)]
    [InlineData(0)]
    public void Given_LatitudeAtBoundary_When_Creating_Then_Succeeds(double latitude)
    {
        var result = CustomPickup.Create(latitude, 0, "Label");

        result.IsSuccess.Should().BeTrue();
        result.Value.Latitude.Should().Be(latitude);
    }

    [Theory]
    [InlineData(-180)]
    [InlineData(180)]
    [InlineData(0)]
    public void Given_LongitudeAtBoundary_When_Creating_Then_Succeeds(double longitude)
    {
        var result = CustomPickup.Create(0, longitude, "Label");

        result.IsSuccess.Should().BeTrue();
        result.Value.Longitude.Should().Be(longitude);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyLabel_When_Creating_Then_ReturnsLabelEmpty(string? label)
    {
        var result = CustomPickup.Create(0, 0, label);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CustomPickup.LabelEmpty");
    }

    [Fact]
    public void Given_LabelTooLong_When_Creating_Then_ReturnsLabelTooLong()
    {
        var label = new string('x', CustomPickup.MaxLabelLength + 1);

        var result = CustomPickup.Create(0, 0, label);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("CustomPickup.LabelTooLong");
    }

    [Fact]
    public void Given_LabelAtMaxLength_When_Creating_Then_Succeeds()
    {
        var label = new string('x', CustomPickup.MaxLabelLength);

        var result = CustomPickup.Create(0, 0, label);

        result.IsSuccess.Should().BeTrue();
        result.Value.Label.Should().Be(label);
    }

    [Fact]
    public void Given_InvalidLatitude_When_Creating_Then_ReturnsTheExactLatitudeError()
    {
        var result = CustomPickup.Create(91.0, 27.6014, "Kaufland Marasti");

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("CustomPickup.LatitudeInvalid");
        result.Error.Message.Should().Be("Latitude must be between -90 and 90.");
    }

    [Fact]
    public void Given_InvalidLongitude_When_Creating_Then_ReturnsTheExactLongitudeError()
    {
        var result = CustomPickup.Create(47.1585, 181.0, "Kaufland Marasti");

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("CustomPickup.LongitudeInvalid");
        result.Error.Message.Should().Be("Longitude must be between -180 and 180.");
    }

    [Fact]
    public void Given_BlankLabel_When_Creating_Then_ReturnsTheExactLabelEmptyError()
    {
        var result = CustomPickup.Create(47.1585, 27.6014, "   ");

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("CustomPickup.LabelEmpty");
        result.Error.Message.Should().Be("Label must not be empty.");
    }

    [Fact]
    public void Given_LabelLongerThanMax_When_Creating_Then_ReturnsTheExactLabelTooLongError()
    {
        var label = new string('x', CustomPickup.MaxLabelLength + 1);

        var result = CustomPickup.Create(47.1585, 27.6014, label);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("CustomPickup.LabelTooLong");
        result.Error.Message.Should().Be($"Label must have at most {CustomPickup.MaxLabelLength} characters.");
    }
}
