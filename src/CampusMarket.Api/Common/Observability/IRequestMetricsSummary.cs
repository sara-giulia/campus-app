namespace CampusMarket.Api.Common.Observability;

// The HTTP request totals since the API started, for the admin dashboard. The implementation
// (Infrastructure/Observability/RequestMetricsSummary) adds up the routes of MetricsRegistry.Snapshot().
public interface IRequestMetricsSummary
{
    RequestTotals Read();
}

// TotalErrors counts the responses with a status code of 500 or more (as MetricsRegistry does).
public sealed record RequestTotals(long TotalRequests, long TotalErrors);
