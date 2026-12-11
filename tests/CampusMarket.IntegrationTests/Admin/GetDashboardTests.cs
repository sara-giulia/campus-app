using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CampusMarket.IntegrationTests.Admin;

// GET /api/v1/admin/dashboard: who may call it, the period, the empty database, the ML part and the system part.
// The numbers counted in the database are in DashboardStatsTests, the cache in DashboardCacheTests.
public sealed class GetDashboardTests : DashboardTestBase
{
    private const string DatabaseCheck = "CampusMarketDbContext";
    private const string MlModelsCheck = "ml-models";

    [Fact]
    public async Task Given_NoToken_When_GettingDashboard_Then_Returns401()
    {
        // Arrange: no AuthenticateAs

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Auth.Unauthorized");
        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task Given_Student_When_GettingDashboard_Then_Returns403()
    {
        // Arrange
        AuthenticateAs(BuyerId);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "Auth.Forbidden");
        await AssertNothingWrittenAsync();
    }

    [Theory]
    [InlineData("1d")]
    [InlineData("7D")]
    [InlineData("TODAY")]
    [InlineData("week")]
    [InlineData("%20")]
    public async Task Given_InvalidPeriod_When_GettingDashboard_Then_Returns400(string period)
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(UrlFor(period));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Dashboard.InvalidPeriod");
        problem.Detail.Should().EndWith("use one of: today, 7d, 30d.");

        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task Given_EmptyDatabase_When_AdminGetsDashboard_Then_Returns200WithZeros()
    {
        // Arrange
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Period.Should().Be("7d");
        body.From.Should().Be(SevenDaysFrom);
        body.To.Should().Be(Now);
        body.GeneratedAt.Should().Be(Now);

        body.Listings.Should().Be(new DashboardListings(new DashboardListingsByStatus(0, 0, 0, 0, 0, 0), 0, 0));
        body.Members.Should().Be(new DashboardMembers(0, 0, 0, 0));
        body.Reports.Should().Be(new DashboardReports(0, 0, 0, 0, 0));
        body.Messages.Should().Be(new DashboardMessages(0, 0, 0));
        body.Trade.Should().Be(new DashboardTrade(0, 0m, 0, 0, 0, 0, 0));
        body.Payments.Should().BeEquivalentTo(new { Pending = 0, Succeeded = 0, Failed = 0 });
        body.Payments.Collected.Should().BeEmpty();
        body.Reviews.Should().Be(new DashboardReviews(0, null));

        // Every host registers v0 of both models at startup; no retraining was ever requested.
        body.Ml.ActiveVersions.Select(v => (v.Model, v.Version, v.Status))
            .Should().Equal((MlModel.Category, 0, ModelVersionStatus.BuiltIn), (MlModel.Spam, 0, ModelVersionStatus.BuiltIn));
        body.Ml.LastRetraining.Should().BeNull();

        body.System.Health.Should().Be(HealthStatus.Healthy);
        body.System.Checks.Should().Equal(
            new DashboardHealthCheck(DatabaseCheck, HealthStatus.Healthy),
            new DashboardHealthCheck(MlModelsCheck, HealthStatus.Healthy));
        body.System.RequestsSinceStart.Should().Be(0);
        body.System.ErrorsSinceStart.Should().Be(0);
        body.System.ErrorRate.Should().Be(0d);

        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task Given_EmptyPeriod_When_AdminGetsDashboard_Then_UsesSevenDays()
    {
        // Arrange
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(UrlFor(""));

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Period.Should().Be("7d");
        body.From.Should().Be(SevenDaysFrom);
        body.To.Should().Be(Now);

        await AssertNothingWrittenAsync();
    }

    [Theory]
    [InlineData("today", 2026, 11, 30)]
    [InlineData("7d", 2026, 11, 24)]
    [InlineData("30d", 2026, 11, 1)]
    public async Task Given_Period_When_AdminGetsDashboard_Then_WindowStartsAtMidnightUtc(
        string period, int year, int month, int day)
    {
        // Arrange
        await using var api = DashboardApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(UrlFor(period));

        // Assert
        var body = await ReadDashboardAsync(response);
        body.Period.Should().Be(period);
        body.From.Should().Be(new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero));
        body.To.Should().Be(Now);
        body.GeneratedAt.Should().Be(Now);

        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task Given_ActivatedVersionAndRetrainingRuns_When_AdminGetsDashboard_Then_ShowsActiveVersionsAndLastRun()
    {
        // Arrange: Category v1 activated through the API (Spam stays on v0), an older failed run and a newer one
        // that failed while training Category.
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var v1 = TestModelVersions.Accepted(MlModel.Category, 1, content, new ModelSettings(MinConfidence: 0.55));
        await SeedAsync(v1, TestModelVersions.ArtifactOf(v1, content));
        AuthenticateAs(AdminId, "Admin");
        (await Client.PostAsync($"/api/v1/admin/ml/models/Category/versions/{v1.Id}/activate", content: null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var older = RetrainingRun.Queue(AdminId, new DateTimeOffset(2026, 11, 20, 8, 0, 0, TimeSpan.Zero)).Value;
        older.FailBeforeStart("The retraining queue is full.", new DateTimeOffset(2026, 11, 20, 8, 0, 1, TimeSpan.Zero));
        var last = RetrainingRun.Queue(AdminId, new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero)).Value;
        last.Start(new DateTimeOffset(2026, 11, 28, 10, 0, 5, TimeSpan.Zero));
        last.ReportProgress(RetrainingStage.TrainingCategory, 15);
        last.Fail("Training failed.", new DateTimeOffset(2026, 11, 28, 10, 2, 0, TimeSpan.Zero));
        await SeedAsync(older, last);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);

        var active = await QueryDbAsync(db => db.ModelVersions.AsNoTracking().Where(v => v.IsActive).ToListAsync());
        var category = active.Single(v => v.Model == MlModel.Category);
        var spam = active.Single(v => v.Model == MlModel.Spam);
        category.Id.Should().Be(v1.Id);
        body.Ml.ActiveVersions.Should().Equal(
            new DashboardActiveVersion(MlModel.Category, 1, ModelVersionStatus.Accepted, category.ActivatedAt),
            new DashboardActiveVersion(MlModel.Spam, 0, ModelVersionStatus.BuiltIn, spam.ActivatedAt));

        body.Ml.LastRetraining.Should().Be(new DashboardRetrainingRun(
            last.Id, RetrainingRunStatus.Failed, RetrainingStage.TrainingCategory, 15,
            new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 11, 28, 10, 2, 0, TimeSpan.Zero)));

        // The dashboard changed nothing: the two runs as seeded, only the activation's audit entry.
        var runs = await QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().CountAsync());
        runs.Should().Be(2);
        var entries = await QueryDbAsync(db => db.Set<AuditEntry>().AsNoTracking().Select(e => e.Action).ToListAsync());
        entries.Should().Equal(AuditAction.ModelVersionActivated);
    }

    [Fact]
    public async Task Given_RequestsAndOneServerError_When_AdminGetsDashboard_Then_CountsThemSinceStart()
    {
        // Arrange: a copy whose commits throw, so a publish answers 500; a 200 and a 401 before it.
        var draft = Draft(Now);
        await SeedAsync(draft);
        await using var api = DashboardApi(services => services.AddScoped<IUnitOfWork, ThrowingUnitOfWork>());
        using var client = api.CreateClient();
        (await client.GetAsync("/api/v1/categories")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync(Url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(SellerId));
        (await client.PostAsync($"/api/v1/listings/{draft.Id}/publish", content: null))
            .StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(AdminId, "Admin"));

        // Act
        var response = await client.GetAsync(Url);

        // Assert: three requests before this one (it is recorded after its answer), one of them a 5xx.
        var body = await ReadDashboardAsync(response);
        body.System.RequestsSinceStart.Should().Be(3);
        body.System.ErrorsSinceStart.Should().Be(1);
        body.System.ErrorRate.Should().Be(0.3333);

        var saved = await QueryDbAsync(db => db.Set<Listing>().AsNoTracking().SingleAsync(l => l.Id == draft.Id));
        saved.Status.Should().Be(ListingStatus.Draft);
        saved.Version.Should().Be(1);
    }

    [Fact]
    public async Task Given_ModelsFolderMissing_When_AdminGetsDashboard_Then_HealthIsUnhealthy()
    {
        // Arrange: a copy whose ML model files are not there, so the ml-models check fails.
        await using var api = Factory.WithWebHostBuilder(builder => builder.UseSetting("Ml:ModelsPath", "no-such-models-folder"));
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.System.Health.Should().Be(HealthStatus.Unhealthy);
        body.System.Checks.Should().Equal(
            new DashboardHealthCheck(DatabaseCheck, HealthStatus.Healthy),
            new DashboardHealthCheck(MlModelsCheck, HealthStatus.Unhealthy));

        await AssertNothingWrittenAsync();
    }

    [Fact]
    public async Task Given_TestHealthCheck_When_AdminGetsDashboard_Then_ChecksAreOrderedByName()
    {
        // Arrange: one more check whose name sorts first (ordinal: upper case before lower case).
        await using var api = DashboardApi(services =>
            services.AddHealthChecks().AddCheck("AA-degraded", () => HealthCheckResult.Degraded()));
        using var client = AdminClient(api);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var body = await ReadDashboardAsync(response);
        body.System.Health.Should().Be(HealthStatus.Degraded);
        body.System.Checks.Select(c => c.Name).Should().Equal("AA-degraded", DatabaseCheck, MlModelsCheck);
        body.System.Checks[0].Status.Should().Be(HealthStatus.Degraded);

        await AssertNothingWrittenAsync();
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Status.Should().Be((int)status);
        problem.Code.Should().Be(code);
        problem.Instance.Should().Be(Url);
    }

    // The dashboard is read-only: still no listing, no member and no audit entry.
    private async Task AssertNothingWrittenAsync()
    {
        var listings = await QueryDbAsync(db => db.Listings.CountAsync());
        listings.Should().Be(0);
        var members = await QueryDbAsync(db => db.Members.CountAsync());
        members.Should().Be(0);
        var entries = await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync());
        entries.Should().Be(0);
    }
}
