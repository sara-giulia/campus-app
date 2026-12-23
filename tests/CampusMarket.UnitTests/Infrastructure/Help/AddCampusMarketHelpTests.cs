using CampusMarket.Api;
using CampusMarket.Api.Common.Help;
using CampusMarket.Api.Infrastructure.Help;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Help;

// Exercises AddCampusMarketHelp on a plain ServiceCollection: binds the Gemini options, registers
// the ICampusMarketAgent typed HttpClient with the right BaseAddress and Timeout, and resolves the
// final agent without hitting the network.
public sealed class AddCampusMarketHelpTests
{
    [Fact]
    public void Given_GeminiSectionConfigured_When_AddingHelp_Then_BindsAgentOptions()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Gemini:ApiKey"] = "secret",
                ["Gemini:Model"] = "gemini-foo",
                ["Gemini:MaxToolIterations"] = "7",
            })
            .Build();
        var services = new ServiceCollection();

        services.AddCampusMarketHelp(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AgentOptions>>().Value;
        options.ApiKey.Should().Be("secret");
        options.Model.Should().Be("gemini-foo");
        options.MaxToolIterations.Should().Be(7);
    }

    [Fact]
    public void Given_NoConfiguration_When_AddingHelp_Then_RegistersGeminiAgentAsICampusMarketAgent()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddCampusMarketHelp(configuration);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<ICampusMarketAgent>().Should().BeOfType<GeminiAgent>();
    }

    [Fact]
    public void Given_NoConfiguration_When_AddingHelp_Then_HttpClientHasGeminiBaseAddressAndTimeout()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCampusMarketHelp(configuration);

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();
        var client = factory.CreateClient(nameof(ICampusMarketAgent));

        client.BaseAddress.Should().Be(new Uri("https://generativelanguage.googleapis.com/"));
        client.Timeout.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Given_ServiceCollection_When_AddingHelp_Then_ReturnsSameServiceCollectionForChaining()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();

        var result = services.AddCampusMarketHelp(configuration);

        result.Should().BeSameAs(services);
    }
}
