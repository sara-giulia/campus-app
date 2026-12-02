using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CampusMarket.UnitTests.Fakes;

// Returns the report set by the test (no real health check runs) and counts the calls.
public sealed class FakeHealthCheckService : HealthCheckService
{
    public HealthReport Report { get; set; } =
        new(new Dictionary<string, HealthReportEntry>(), TimeSpan.Zero);

    public int CheckCount { get; private set; }

    public override Task<HealthReport> CheckHealthAsync(
        Func<HealthCheckRegistration, bool>? predicate, CancellationToken cancellationToken = default)
    {
        CheckCount++;
        return Task.FromResult(Report);
    }
}
