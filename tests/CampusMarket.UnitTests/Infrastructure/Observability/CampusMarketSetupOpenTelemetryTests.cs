using CampusMarket.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace CampusMarket.UnitTests.Infrastructure.Observability;

// AddCampusMarketOpenTelemetry (CampusMarketSetup.Observability) is the OTLP tracing + metrics bootstrap.
// Every branch is covered here: Otel:Enabled off (early return), Otel:Enabled on with and without an
// endpoint (OTLP exporter branch), plus the AspNetCore request filter that skips /health traces.
public class CampusMarketSetupOpenTelemetryTests
{
    private static IConfiguration BuildConfig(Dictionary<string, string?> settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

    [Fact]
    public void Given_OtelDisabled_When_AddingOpenTelemetry_Then_DoesNotRegisterTracerOrMeterProvider()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfig(new Dictionary<string, string?> { ["Otel:Enabled"] = "false" });

        services.AddCampusMarketOpenTelemetry(configuration);

        using var provider = services.BuildServiceProvider();
        provider.GetService<TracerProvider>().Should().BeNull();
        provider.GetService<MeterProvider>().Should().BeNull();
    }

    [Fact]
    public void Given_OtelMissing_When_AddingOpenTelemetry_Then_DoesNotRegisterTracerOrMeterProvider()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfig(new Dictionary<string, string?>());

        services.AddCampusMarketOpenTelemetry(configuration);

        using var provider = services.BuildServiceProvider();
        provider.GetService<TracerProvider>().Should().BeNull();
        provider.GetService<MeterProvider>().Should().BeNull();
    }

    [Fact]
    public void Given_OtelEnabledWithEndpoint_When_AddingOpenTelemetry_Then_RegistersTracerAndMeterProvider()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfig(new Dictionary<string, string?>
        {
            ["Otel:Enabled"] = "true",
            ["Otel:Endpoint"] = "http://localhost:4317",
            ["Otel:ServiceName"] = "campus-market-api-test",
        });

        services.AddCampusMarketOpenTelemetry(configuration);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<TracerProvider>().Should().NotBeNull();
        provider.GetRequiredService<MeterProvider>().Should().NotBeNull();
    }

    [Fact]
    public void Given_OtelEnabledWithoutEndpoint_When_AddingOpenTelemetry_Then_RegistersProvidersWithoutOtlpExporter()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfig(new Dictionary<string, string?>
        {
            ["Otel:Enabled"] = "true",
            ["Otel:Endpoint"] = "",
        });

        services.AddCampusMarketOpenTelemetry(configuration);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<TracerProvider>().Should().NotBeNull();
        provider.GetRequiredService<MeterProvider>().Should().NotBeNull();
    }

    [Fact]
    public void Given_OtelEnabledWithWhitespaceEndpoint_When_AddingOpenTelemetry_Then_RegistersProvidersWithoutOtlpExporter()
    {
        var services = new ServiceCollection();
        var configuration = BuildConfig(new Dictionary<string, string?>
        {
            ["Otel:Enabled"] = "true",
            ["Otel:Endpoint"] = "   ",
        });

        services.AddCampusMarketOpenTelemetry(configuration);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<TracerProvider>().Should().NotBeNull();
        provider.GetRequiredService<MeterProvider>().Should().NotBeNull();
    }

    [Fact]
    public void Given_HealthRequest_When_FilteringForTracing_Then_ReturnsFalse()
    {
        var context = new DefaultHttpContext { Request = { Path = "/health" } };

        CampusMarketSetup.IsNotHealthRequest(context).Should().BeFalse();
    }

    [Fact]
    public void Given_HealthSubpathRequest_When_FilteringForTracing_Then_ReturnsFalse()
    {
        var context = new DefaultHttpContext { Request = { Path = "/health/ready" } };

        CampusMarketSetup.IsNotHealthRequest(context).Should().BeFalse();
    }

    [Fact]
    public void Given_NonHealthRequest_When_FilteringForTracing_Then_ReturnsTrue()
    {
        var context = new DefaultHttpContext { Request = { Path = "/api/v1/listings" } };

        CampusMarketSetup.IsNotHealthRequest(context).Should().BeTrue();
    }
}
