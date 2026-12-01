using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Domain.ModelVersions;

public class ModelSettingsTests
{
    [Fact]
    public void Given_None_When_Reading_Then_BothThresholdsAreNullAndValid()
    {
        var settings = ModelSettings.None;

        settings.Threshold.Should().BeNull();
        settings.MinConfidence.Should().BeNull();
        settings.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(1.0, 1.0)]
    [InlineData(0.5, null)]
    [InlineData(null, 0.5)]
    public void Given_ThresholdsWithinZeroToOne_When_CheckingIsValid_Then_ReturnsTrue(double? threshold, double? minConfidence)
    {
        var settings = new ModelSettings(threshold, minConfidence);

        settings.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(-0.01, 0.5)]
    [InlineData(1.01, 0.5)]
    [InlineData(0.5, -0.01)]
    [InlineData(0.5, 1.01)]
    public void Given_OneThresholdOutsideZeroToOne_When_CheckingIsValid_Then_ReturnsFalse(double? threshold, double? minConfidence)
    {
        var settings = new ModelSettings(threshold, minConfidence);

        settings.IsValid.Should().BeFalse();
    }
}
