using CampusMarket.Api.Common.Observability;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeRequestMetricsSummary : IRequestMetricsSummary
{
    public RequestTotals Totals { get; set; } = new(0, 0);

    public int ReadCount { get; private set; }

    public RequestTotals Read()
    {
        ReadCount++;
        return Totals;
    }
}
