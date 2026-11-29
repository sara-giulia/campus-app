using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.ML;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.ML;

// Ml:Duplicates:Threshold is validated by AddCampusMarketMl (ValidateOnStart). Only the options are
// resolved here: the ML models are registered but never loaded.
public class DuplicateListingOptionsValidationTests
{
    private static ServiceProvider BuildProvider(string? threshold)
    {
        var settings = new Dictionary<string, string?>();
        if (threshold is not null)
            settings["Ml:Duplicates:Threshold"] = threshold;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddCampusMarketMl(configuration).BuildServiceProvider();
    }

    [Fact]
    public void Given_NewOptions_When_Reading_Then_ThresholdIs088AndSectionIsMlDuplicates()
    {
        var options = new DuplicateListingOptions();

        options.Threshold.Should().Be(0.88);
        DuplicateListingOptions.SectionName.Should().Be("Ml:Duplicates");
    }

    [Fact]
    public void Given_NoSetting_When_ResolvingOptions_Then_UsesTheDefaultThreshold()
    {
        using var provider = BuildProvider(null);

        var options = provider.GetRequiredService<IOptions<DuplicateListingOptions>>().Value;

        options.Threshold.Should().Be(0.88);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("0.75", 0.75)]
    [InlineData("1", 1)]
    public void Given_ThresholdBetweenZeroAndOne_When_ResolvingOptions_Then_ReadsTheConfiguredValue(string value, double expected)
    {
        using var provider = BuildProvider(value);

        var options = provider.GetRequiredService<IOptions<DuplicateListingOptions>>().Value;

        options.Threshold.Should().Be(expected);
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("1.01")]
    public void Given_ThresholdOutsideZeroToOne_When_ResolvingOptions_Then_ThrowsWithTheMessage(string value)
    {
        using var provider = BuildProvider(value);

        Action act = () => _ = provider.GetRequiredService<IOptions<DuplicateListingOptions>>().Value;

        act.Should().Throw<OptionsValidationException>()
            .Which.Failures.Should().Equal("Ml:Duplicates:Threshold must be between 0 and 1.");
    }

    [Fact]
    public void Given_Configuration_When_Adding_Then_RegistersAValidatorForTheThreshold()
    {
        var services = new ServiceCollection().AddCampusMarketMl(new ConfigurationBuilder().Build());

        services.Should().Contain(d => d.ServiceType == typeof(IValidateOptions<DuplicateListingOptions>));
    }
}
