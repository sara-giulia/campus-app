using CampusMarket.Api;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Infrastructure.Translation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace CampusMarket.UnitTests.Infrastructure.Translation;

// AddTranslation picks the ITranslator from DEEPL_API_KEY and the environment: DeepL when a key is set
// (api-free.deepl.com for a ":fx" key, api.deepl.com otherwise), the fake translator in Development and
// in tests, the unavailable translator in Production without a key.
public sealed class TranslatorRegistrationTests
{
    private static ServiceProvider Build(string environment, string? apiKey, bool? backgroundEnabled = null)
    {
        var values = new Dictionary<string, string?> { ["DEEPL_API_KEY"] = apiKey };
        if (backgroundEnabled is not null)
            values["Translation:BackgroundEnabled"] = backgroundEnabled.Value.ToString();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new FakeHostEnvironment(environment));
        CampusMarketSetup.AddTranslation(services, configuration);
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Test")]
    public void Given_NoKeyOutsideProduction_When_Adding_Then_RegistersFakeTranslator(string environment)
    {
        using var provider = Build(environment, apiKey: null);

        provider.GetRequiredService<ITranslator>().Should().BeOfType<FakeTranslator>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_NoOrBlankKeyInProduction_When_Adding_Then_RegistersUnavailableTranslator(string? apiKey)
    {
        using var provider = Build("Production", apiKey);

        provider.GetRequiredService<ITranslator>().Should().BeOfType<UnavailableTranslator>();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Given_ApiKey_When_Adding_Then_RegistersDeepLTranslatorInAnyEnvironment(string environment)
    {
        using var provider = Build(environment, "secret-key");

        provider.GetRequiredService<ITranslator>().Should().BeOfType<DeepLTranslator>();
    }

    [Fact]
    public void Given_FreeKey_When_Adding_Then_DeepLClientUsesTheFreeEndpoint()
    {
        using var provider = Build("Production", "  secret-key:fx  ");

        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(DeepLTranslator));

        client.BaseAddress.Should().Be(new Uri(DeepLTranslator.BaseAddressFor("secret-key:fx")));
        client.BaseAddress!.Host.Should().Be("api-free.deepl.com");
    }

    [Fact]
    public void Given_ProKey_When_Adding_Then_DeepLClientUsesTheProEndpoint()
    {
        using var provider = Build("Production", "secret-key");

        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(DeepLTranslator));

        client.BaseAddress!.Host.Should().Be("api.deepl.com");
    }

    [Fact]
    public void Given_Adding_When_Resolving_Then_TranslatorIsASingleton()
    {
        using var provider = Build("Development", apiKey: null);

        provider.GetRequiredService<ITranslator>().Should().BeSameAs(provider.GetRequiredService<ITranslator>());
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Given_BackgroundSetting_When_Adding_Then_RegistersTheHostedServicesOnlyWhenEnabled(bool enabled, int expected)
    {
        using var provider = Build("Development", apiKey: null, backgroundEnabled: enabled);

        provider.GetServices<IHostedService>()
            .Count(s => s is TranslationService or TranslationBackfillService)
            .Should().Be(expected);
    }

    [Fact]
    public void Given_KnownRemoteAddress_When_GettingPartitionKey_Then_ReturnsTheAddress()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("203.0.113.7");

        CampusMarketSetup.ClientPartitionKey(context).Should().Be("203.0.113.7");
    }

    [Fact]
    public void Given_UnknownRemoteAddress_When_GettingPartitionKey_Then_ReturnsUnknown()
    {
        CampusMarketSetup.ClientPartitionKey(new DefaultHttpContext()).Should().Be("unknown");
    }

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "CampusMarket.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
