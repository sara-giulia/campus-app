using CampusMarket.Api;
using CampusMarket.Api.Common.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Common.Auth;

// Auth:Lockout is bound and validated by AddCampusMarket (ValidateOnStart). Only IOptions<LockoutOptions>
// is resolved: nothing else that AddCampusMarket registers is ever built.
public class LockoutOptionsTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string?> lockout)
    {
        var settings = lockout.ToDictionary(p => $"Auth:Lockout:{p.Key}", p => p.Value);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddCampusMarket(configuration).BuildServiceProvider();
    }

    private static LockoutOptions Resolve(Dictionary<string, string?> lockout)
    {
        using var provider = BuildProvider(lockout);
        return provider.GetRequiredService<IOptions<LockoutOptions>>().Value;
    }

    [Fact]
    public void Given_NewOptions_When_Reading_Then_DefaultsAreFiveFailuresInFifteenMinutesLockFifteenMinutes()
    {
        var options = new LockoutOptions();

        options.MaxFailedAttempts.Should().Be(5);
        options.FailureWindow.Should().Be(TimeSpan.FromMinutes(15));
        options.LockoutDuration.Should().Be(TimeSpan.FromMinutes(15));
        LockoutOptions.SectionName.Should().Be("Auth:Lockout");
    }

    [Fact]
    public void Given_NoSetting_When_ResolvingOptions_Then_UsesTheDefaults()
    {
        var options = Resolve(new Dictionary<string, string?>());

        options.MaxFailedAttempts.Should().Be(5);
        options.FailureWindow.Should().Be(TimeSpan.FromMinutes(15));
        options.LockoutDuration.Should().Be(TimeSpan.FromMinutes(15));
    }

    [Fact]
    public void Given_SmallestValidValues_When_ResolvingOptions_Then_ReadsThem()
    {
        var options = Resolve(new Dictionary<string, string?>
        {
            ["MaxFailedAttempts"] = "1",
            ["FailureWindow"] = "00:00:01",
            ["LockoutDuration"] = "00:00:01",
        });

        options.MaxFailedAttempts.Should().Be(1);
        options.FailureWindow.Should().Be(TimeSpan.FromSeconds(1));
        options.LockoutDuration.Should().Be(TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Given_MaxFailedAttemptsBelowOne_When_ResolvingOptions_Then_ThrowsWithTheMessage(string value)
    {
        using var provider = BuildProvider(new Dictionary<string, string?> { ["MaxFailedAttempts"] = value });

        Action act = () => _ = provider.GetRequiredService<IOptions<LockoutOptions>>().Value;

        act.Should().Throw<OptionsValidationException>()
            .Which.Failures.Should().Equal("Auth:Lockout:MaxFailedAttempts must be at least 1.");
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:01:00")]
    public void Given_FailureWindowNotPositive_When_ResolvingOptions_Then_ThrowsWithTheMessage(string value)
    {
        using var provider = BuildProvider(new Dictionary<string, string?> { ["FailureWindow"] = value });

        Action act = () => _ = provider.GetRequiredService<IOptions<LockoutOptions>>().Value;

        act.Should().Throw<OptionsValidationException>()
            .Which.Failures.Should().Equal("Auth:Lockout:FailureWindow must be positive.");
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:01:00")]
    public void Given_LockoutDurationNotPositive_When_ResolvingOptions_Then_ThrowsWithTheMessage(string value)
    {
        using var provider = BuildProvider(new Dictionary<string, string?> { ["LockoutDuration"] = value });

        Action act = () => _ = provider.GetRequiredService<IOptions<LockoutOptions>>().Value;

        act.Should().Throw<OptionsValidationException>()
            .Which.Failures.Should().Equal("Auth:Lockout:LockoutDuration must be positive.");
    }
}
