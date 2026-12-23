using CampusMarket.Api.Common.Events;
using CampusMarket.Api.Common.Listings;
using CampusMarket.Api.Common.Observability;
using CampusMarket.Api.Features.Listings;
using CampusMarket.Api.Infrastructure.Events;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.Api.Infrastructure.Observability;
using CampusMarket.Api.Infrastructure.Persistence;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace CampusMarket.Api;

// Meters and in-app observability: a named Meter (OpenTelemetry can read it later),
// an in-memory aggregator served at /api/v1/admin/metrics, the health checks that
// GET /health exposes, the output cache for cacheable endpoints, the listing cache
// that the search clears, the live-event bus for SSE notifications, and the CORS
// policy for the Vite dev server.
public static partial class CampusMarketSetup
{
    internal static IServiceCollection AddCampusMarketObservability(this IServiceCollection services)
    {
        // Observability: a named Meter (OpenTelemetry can read it later) and
        // an in-memory aggregator served at /api/v1/admin/metrics. Singletons
        // so counters survive across requests.
        services.AddSingleton<CampusMarketMeters>();
        services.AddSingleton<MetricsRegistry>();
        services.AddSingleton<IRequestMetricsSummary, RequestMetricsSummary>();
        return services;
    }

    // OpenTelemetry: tracing + metrics shipped over OTLP to a collector (Grafana / Jaeger / OTEL collector).
    // Off by default (Otel:Enabled false in appsettings), so local dev without a collector is unaffected. In
    // production, set Otel:Enabled=true and Otel:Endpoint to the collector URL; no code change needed.
    internal static IServiceCollection AddCampusMarketOpenTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        if (!configuration.GetValue("Otel:Enabled", false)) return services;

        var endpoint = configuration.GetValue<string>("Otel:Endpoint");
        var serviceName = configuration.GetValue("Otel:ServiceName", "campus-market-api")!;

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(options => options.Filter = IsNotHealthRequest)
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation();
                if (!string.IsNullOrWhiteSpace(endpoint))
                    tracing.AddOtlpExporter(options => options.Endpoint = new Uri(endpoint));
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddMeter(CampusMarketMeters.MeterName);
                if (!string.IsNullOrWhiteSpace(endpoint))
                    metrics.AddOtlpExporter(options => options.Endpoint = new Uri(endpoint));
            });

        return services;
    }

    // The health probe hits /health on every scrape and the trace pipeline would store one span per
    // probe; filtering it out at the AspNetCore instrumentation keeps those probes out of the tracer.
    internal static bool IsNotHealthRequest(Microsoft.AspNetCore.Http.HttpContext context) =>
        !context.Request.Path.StartsWithSegments("/health");

    internal static IServiceCollection AddCampusMarketHealthAndCache(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LiveEventsOptions>()
            .Bind(configuration.GetSection(LiveEventsOptions.SectionName))
            .Validate(o => o.HeartbeatSeconds is >= 1 and <= 300, "LiveEvents:HeartbeatSeconds must be between 1 and 300.")
            .ValidateOnStart();
        // One instance for the whole app: every request and the unit of work see the same open connections.
        services.AddSingleton<ILiveEvents, InMemoryLiveEvents>();

        // GET /health: the API is up and can reach the database.
        services.AddHealthChecks()
            .AddDbContextCheck<CampusMarketDbContext>(tags: ["ready"])
            .AddCheck<MlModelsHealthCheck>("ml-models", tags: ["ready"]);
        services.AddOutputCache();
        // For ListingIndexService (Infrastructure), which clears the cached search results through Common.
        services.AddSingleton<IListingsCache, ListingsCache>();

        return services;
    }

    // The web frontend runs on another origin (Vite on :5173 in development),
    // so the browser needs CORS. Only the origins in Cors:AllowedOrigins are allowed;
    // the access token goes in the Authorization header, and the refresh cookie is only used same-origin
    // (the SPA is served by the API, the Vite server proxies /api), so no cross-origin cookies (no AllowCredentials).
    // GetChildren instead of Get<string[]>() ?? []: a missing section simply gives no origins.
    internal static IServiceCollection AddCampusMarketCors(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").GetChildren()
            .Select(origin => origin.Value!)
            .ToArray();
        services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy => policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Location")));

        return services;
    }
}
