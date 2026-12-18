using CampusMarket.Api.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using Moq;

namespace CampusMarket.UnitTests.Infrastructure.Logging;

public class LoggingExtensionsTests
{
    private static ServiceProvider Build(string environmentName)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(environmentName);

        return new ServiceCollection()
            .AddLogging(logging => logging.AddCampusMarketLogging(environment.Object))
            .BuildServiceProvider();
    }

    [Fact]
    public void Given_Production_When_AddingLogging_Then_ConsoleUsesJsonWithScopes()
    {
        using var provider = Build(Environments.Production);

        var console = provider.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value;
        var json = provider.GetRequiredService<IOptionsMonitor<JsonConsoleFormatterOptions>>().CurrentValue;

        console.FormatterName.Should().Be(ConsoleFormatterNames.Json);
        json.IncludeScopes.Should().BeTrue();
        json.UseUtcTimestamp.Should().BeTrue();
        json.TimestampFormat.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    public void Given_NotProduction_When_AddingLogging_Then_ConsoleIsNotChanged(string environmentName)
    {
        using var provider = Build(environmentName);

        provider.GetServices<ILoggerProvider>().Should().BeEmpty();
    }
}
