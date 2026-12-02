using CampusMarket.Api.Common.Admin;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CampusMarket.IntegrationTests.Admin;

// CachedDashboardStatsReader: the database numbers of a period are counted at most every 30 s (one cache entry per
// period, on the host's IMemoryCache whose clock is the test clock); the ML versions, the health checks and the
// request totals are read on every call. A listing seeded between two calls shows whether the numbers were counted
// again.
public sealed class DashboardCacheTests : DashboardTestBase
{
    // Switched by the tests: the extra health check is Healthy while it is true.
    private bool _switchHealthy = true;

    [Fact]
    public async Task Given_SecondCallWithin30Seconds_When_AdminGetsDashboard_Then_NumbersCachedButMlHealthAndRequestsFresh()
    {
        // Arrange: a first call counts one listing; 29 s later there is a second listing, Category v1 is active
        // and the extra health check is Unhealthy.
        await SeedAsync(Active(Before));
        await using var api = DashboardApi(services =>
            services.AddHealthChecks().AddCheck("switch", () => _switchHealthy ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy()));
        using var client = AdminClient(api);
        var first = await GetDashboardAsync(client, Url);
        first.Listings.ByStatus.Active.Should().Be(1);

        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var v1 = TestModelVersions.Accepted(MlModel.Category, 1, content, ModelSettings.None);
        await SeedAsync(Active(From), v1, TestModelVersions.ArtifactOf(v1, content));
        await QueryDbAsync(db => db.ModelVersions
            .Where(v => v.Model == MlModel.Category)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.IsActive, false)));
        await QueryDbAsync(db => db.ModelVersions
            .Where(v => v.Id == v1.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.IsActive, true)));
        _switchHealthy = false;
        Clock.Advance(TimeSpan.FromSeconds(29));

        // Act
        var response = await client.GetAsync(Url);

        // Assert: the same numbers and GeneratedAt; To, ML, health and requests are new.
        var second = await ReadDashboardAsync(response);
        second.GeneratedAt.Should().Be(Now);
        second.To.Should().Be(Now.AddSeconds(29));
        second.Listings.Should().Be(first.Listings);
        second.Listings.ByStatus.Active.Should().Be(1);
        second.Ml.ActiveVersions.Select(v => (v.Model, v.Version))
            .Should().Equal((MlModel.Category, 1), (MlModel.Spam, 0));
        second.System.Health.Should().Be(HealthStatus.Unhealthy);
        second.System.Checks.Single(c => c.Name == "switch").Status.Should().Be(HealthStatus.Unhealthy);
        first.System.RequestsSinceStart.Should().Be(0);
        second.System.RequestsSinceStart.Should().Be(1);

        var listings = await QueryDbAsync(db => db.Listings.CountAsync());
        listings.Should().Be(2);
    }

    [Fact]
    public async Task Given_30SecondsPassed_When_AdminGetsDashboard_Then_NumbersCountedAgain()
    {
        // Arrange: the entry expires exactly 30 s after it was set.
        await SeedAsync(Active(Before));
        await using var api = DashboardApi();
        using var client = AdminClient(api);
        (await GetDashboardAsync(client, Url)).Listings.ByStatus.Active.Should().Be(1);
        await SeedAsync(Active(From));
        Clock.Advance(TimeSpan.FromSeconds(30));

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.GeneratedAt.Should().Be(Now.AddSeconds(30));
        body.To.Should().Be(Now.AddSeconds(30));
        body.Listings.ByStatus.Active.Should().Be(2);
        body.Listings.New.Should().Be(1);

        var listings = await QueryDbAsync(db => db.Listings.CountAsync());
        listings.Should().Be(2);
    }

    [Fact]
    public async Task Given_OtherPeriodCached_When_AdminGetsDashboard_Then_EachPeriodHasItsOwnEntry()
    {
        // Arrange: 7d is cached with one listing; then a second listing; today is counted now (two listings).
        await SeedAsync(Active(Before));
        await using var api = DashboardApi();
        using var client = AdminClient(api);
        var sevenDays = await GetDashboardAsync(client, UrlFor("7d"));
        await SeedAsync(Active(Now));
        Clock.Advance(TimeSpan.FromSeconds(10));
        var today = await GetDashboardAsync(client, UrlFor("today"));
        today.GeneratedAt.Should().Be(Now.AddSeconds(10));
        today.Listings.ByStatus.Active.Should().Be(2);
        today.Listings.New.Should().Be(1);

        // Act: 7d again, without a period (the default is the same entry).
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Period.Should().Be("7d");
        body.GeneratedAt.Should().Be(sevenDays.GeneratedAt);
        body.GeneratedAt.Should().Be(Now);
        body.Listings.ByStatus.Active.Should().Be(1);

        var listings = await QueryDbAsync(db => db.Listings.CountAsync());
        listings.Should().Be(2);
    }

    [Fact]
    public async Task Given_NullEntryInCache_When_AdminGetsDashboard_Then_NumbersCountedAndCached()
    {
        // Arrange: the 7d key holds null (an entry without numbers), so it is treated as missing.
        await SeedAsync(Active(Before));
        await using var api = DashboardApi();
        using var client = AdminClient(api);
        var cache = api.Services.GetRequiredService<IMemoryCache>();
        cache.Set<DashboardCounts?>(CachedDashboardStatsReader.CacheKeyPrefix + "7d", null);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.GeneratedAt.Should().Be(Now);
        body.Listings.ByStatus.Active.Should().Be(1);
        cache.Get<DashboardCounts>(CachedDashboardStatsReader.CacheKeyPrefix + "7d")!.GeneratedAt.Should().Be(Now);

        var listings = await QueryDbAsync(db => db.Listings.CountAsync());
        listings.Should().Be(1);
    }
}
