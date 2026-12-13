using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Admin;

// Base of the admin dashboard tests. DashboardApi is a copy of the host on the same database whose TimeProvider
// and IMemoryCache clock are one ManualTimeProvider that starts at Now, so the period windows are exact and the
// 30 s cache of CachedDashboardStatsReader expires only when a test moves the clock.
public abstract class DashboardTestBase : IntegrationTestBase
{
    protected const string Url = "/api/v1/admin/dashboard";

    protected static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    protected static readonly Guid SellerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    protected static readonly Guid BuyerId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    // Monday 30 November 2026, 15:30 UTC, and the start of each period at 00:00 UTC.
    protected static readonly DateTimeOffset Now = new(2026, 11, 30, 15, 30, 0, TimeSpan.Zero);
    protected static readonly DateTimeOffset TodayFrom = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
    protected static readonly DateTimeOffset SevenDaysFrom = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);
    protected static readonly DateTimeOffset ThirtyDaysFrom = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

    // The default period is 7d: Before is one microsecond (the PostgreSQL precision) before its start.
    protected static readonly DateTimeOffset From = SevenDaysFrom;
    protected static readonly DateTimeOffset Before = SevenDaysFrom.AddTicks(-10);

    protected ManualTimeProvider Clock { get; } = new(Now);

    // A copy of the host with the test clock; configure adds more test services.
    protected WebApplicationFactory<Program> DashboardApi(Action<IServiceCollection>? configure = null) =>
        Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.Configure<MemoryCacheOptions>(options => options.Clock = new TimeProviderCacheClock(Clock));
            configure?.Invoke(services);
        }));

    protected static HttpClient AdminClient(WebApplicationFactory<Program> api)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(AdminId, "Admin"));
        return client;
    }

    protected static string UrlFor(string period) => $"{Url}?period={period}";

    // Checks the 200 and reads the dashboard.
    protected static async Task<GetDashboardResponse> ReadDashboardAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetDashboardResponse>(Json);
        return body!;
    }

    // Arrange (Act helper for the cache tests): one dashboard call that must answer 200.
    protected static async Task<GetDashboardResponse> GetDashboardAsync(HttpClient client, string url) =>
        await ReadDashboardAsync(await client.GetAsync(url));

    protected static Listing Draft(DateTimeOffset createdAt, Guid? sellerId = null) =>
        Listing.Create(new Listing.NewListing(sellerId ?? SellerId, "Manual POO", Category.Textbook, Condition.Good, 50m, createdAt)).Value;

    protected static Listing Active(DateTimeOffset createdAt, Guid? sellerId = null)
    {
        var listing = Draft(createdAt, sellerId);
        listing.Publish(createdAt.AddDays(60));
        return listing;
    }
}
