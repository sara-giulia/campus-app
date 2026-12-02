using CampusMarket.Api.Common.Observability;
using CampusMarket.Api.Infrastructure.Observability;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Infrastructure.Observability;

public class RequestMetricsSummaryTests
{
    private const string ListingsRoute = "/api/v1/listings";
    private const string MembersRoute = "/api/v1/members";

    [Fact]
    public void Given_NothingRecorded_When_Reading_Then_ReturnsZeroTotals()
    {
        using var meters = new CampusMarketMeters();
        var summary = new RequestMetricsSummary(new MetricsRegistry(meters, new ManualTimeProvider()));

        var totals = summary.Read();

        totals.Should().Be(new RequestTotals(0, 0));
    }

    [Fact]
    public void Given_RequestsOnTwoRoutes_When_Reading_Then_AddsUpRequestsAndErrorsOfEveryRoute()
    {
        using var meters = new CampusMarketMeters();
        var registry = new MetricsRegistry(meters, new ManualTimeProvider());
        registry.RecordRequest(ListingsRoute, "GET", 200, 10);
        registry.RecordRequest(ListingsRoute, "GET", 500, 10);
        registry.RecordRequest(ListingsRoute, "GET", 404, 10);
        registry.RecordRequest(MembersRoute, "POST", 201, 5);
        registry.RecordRequest(MembersRoute, "POST", 503, 5);
        var summary = new RequestMetricsSummary(registry);

        var totals = summary.Read();

        totals.Should().Be(new RequestTotals(5, 2));
    }

    [Fact]
    public void Given_OnlyClientErrors_When_Reading_Then_ErrorsAreZero()
    {
        using var meters = new CampusMarketMeters();
        var registry = new MetricsRegistry(meters, new ManualTimeProvider());
        registry.RecordRequest(ListingsRoute, "GET", 400, 1);
        registry.RecordRequest(ListingsRoute, "GET", 499, 1);
        var summary = new RequestMetricsSummary(registry);

        var totals = summary.Read();

        totals.Should().Be(new RequestTotals(2, 0));
    }

    [Fact]
    public void Given_MoreRequestsAfterARead_When_ReadingAgain_Then_ReturnsTheNewTotals()
    {
        using var meters = new CampusMarketMeters();
        var registry = new MetricsRegistry(meters, new ManualTimeProvider());
        var summary = new RequestMetricsSummary(registry);
        registry.RecordRequest(ListingsRoute, "GET", 200, 1);
        summary.Read();
        registry.RecordRequest(ListingsRoute, "GET", 500, 1);

        var totals = summary.Read();

        totals.Should().Be(new RequestTotals(2, 1));
    }
}
