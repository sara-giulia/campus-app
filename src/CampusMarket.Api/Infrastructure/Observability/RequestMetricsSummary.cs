using CampusMarket.Api.Common.Observability;

namespace CampusMarket.Api.Infrastructure.Observability;

// Reads the in-memory MetricsRegistry (one snapshot, so requests and errors come from the same moment)
// and adds up every route. Singleton, like the registry.
public sealed class RequestMetricsSummary(MetricsRegistry registry) : IRequestMetricsSummary
{
    public RequestTotals Read()
    {
        var endpoints = registry.Snapshot().Endpoints;
        return new RequestTotals(endpoints.Sum(e => e.Requests), endpoints.Sum(e => e.Errors));
    }
}
