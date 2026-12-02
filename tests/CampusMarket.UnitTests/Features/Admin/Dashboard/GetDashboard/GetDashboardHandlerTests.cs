using CampusMarket.Api.Common.Admin;
using CampusMarket.Api.Common.Observability;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CampusMarket.UnitTests.Features.Admin.Dashboard.GetDashboard;

public class GetDashboardHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 15, 14, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset GeneratedAt = new(2026, 3, 15, 14, 29, 40, TimeSpan.Zero);
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid RunId = new("33333333-3333-3333-3333-333333333333");
    private static readonly string Sha = new('a', 64);
    private static readonly string[] NoReasons = [];

    private sealed record Setup(
        FakeDashboardStatsReader Stats,
        FakeModelVersionRepository Versions,
        FakeRetrainingRunRepository Runs,
        FakeRequestMetricsSummary Requests,
        FakeHealthCheckService Health,
        GetDashboardHandler Handler);

    private static Setup Build() => Build(Now);

    private static Setup Build(DateTimeOffset now)
    {
        var stats = new FakeDashboardStatsReader();
        var versions = new FakeModelVersionRepository();
        var runs = new FakeRetrainingRunRepository();
        var requests = new FakeRequestMetricsSummary();
        var health = new FakeHealthCheckService();
        var handler = new GetDashboardHandler(stats, versions, runs, requests, health, new FixedTimeProvider(now));
        return new Setup(stats, versions, runs, requests, health, handler);
    }

    private static Task<Result<GetDashboardResponse>> Handle(Setup setup, string? period) =>
        setup.Handler.HandleAsync(new GetDashboardQuery(period), CancellationToken.None);

    private static DateTimeOffset UtcMidnight(int year, int month, int day) =>
        new(year, month, day, 0, 0, 0, TimeSpan.Zero);

    private static DashboardCounts FullCounts(ReviewCounts reviews) => new(
        GeneratedAt,
        new ListingCounts(1, 2, 3, 4, 5, 6, 7, 8),
        new MemberCounts(11, 12, 13, 14),
        new ReportCounts(21, 22, 23, 24, 25),
        new MessageCounts(31, 32, 33),
        new TradeCounts(41, 1234.5m, 42, 43, 44, 45, 46),
        new PaymentCounts(51, 52, 53, [new CurrencyAmount("eur", 990), new CurrencyAmount("ron", 15000)]),
        reviews);

    private static HealthReport Report(params (string Name, HealthStatus Status)[] entries) => new(
        entries.ToDictionary(e => e.Name, e => new HealthReportEntry(e.Status, null, TimeSpan.Zero, null, null)),
        TimeSpan.Zero);

    private static TrainedModel Trained(MlModel model, int version) => new(
        model, version, RunId, AdminId, Now.AddDays(-1), "SdcaMaximumEntropy", ModelSettings.None, null, 100, 5,
        Sha, Sha);

    private static ModelVersion ActiveTrained(MlModel model, int version, DateTimeOffset activatedAt)
    {
        var modelVersion = ModelVersion.CreateTrained(Trained(model, version), NoReasons).Value;
        modelVersion.Activate(AdminId, activatedAt);
        return modelVersion;
    }

    private static ModelVersion ActiveBuiltIn(MlModel model, int version, DateTimeOffset activatedAt)
    {
        var modelVersion = ModelVersion.CreateBuiltIn(model, version, Sha, activatedAt).Value;
        modelVersion.Activate(null, activatedAt);
        return modelVersion;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Given_NoPeriod_When_Handling_Then_UsesSevenDays(string? period)
    {
        var setup = Build();

        var result = await Handle(setup, period);

        result.IsSuccess.Should().BeTrue();
        result.Value.Period.Should().Be("7d");
        result.Value.From.Should().Be(UtcMidnight(2026, 3, 9));
        setup.Stats.Calls.Should().Equal(("7d", UtcMidnight(2026, 3, 9), Now));
    }

    [Fact]
    public async Task Given_Today_When_Handling_Then_WindowStartsAtMidnightUtcToday()
    {
        var setup = Build();

        var result = await Handle(setup, "today");

        result.IsSuccess.Should().BeTrue();
        result.Value.Period.Should().Be("today");
        result.Value.From.Should().Be(UtcMidnight(2026, 3, 15));
        result.Value.To.Should().Be(Now);
        setup.Stats.Calls.Should().Equal(("today", UtcMidnight(2026, 3, 15), Now));
    }

    [Fact]
    public async Task Given_SevenDays_When_Handling_Then_WindowIsSevenCalendarDaysIncludingToday()
    {
        var setup = Build();

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Period.Should().Be("7d");
        result.Value.From.Should().Be(UtcMidnight(2026, 3, 9));
        result.Value.To.Should().Be(Now);
        setup.Stats.Calls.Should().Equal(("7d", UtcMidnight(2026, 3, 9), Now));
    }

    [Fact]
    public async Task Given_ThirtyDays_When_Handling_Then_WindowIsThirtyCalendarDaysIncludingToday()
    {
        var setup = Build();

        var result = await Handle(setup, "30d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Period.Should().Be("30d");
        result.Value.From.Should().Be(UtcMidnight(2026, 2, 14));
        result.Value.To.Should().Be(Now);
        setup.Stats.Calls.Should().Equal(("30d", UtcMidnight(2026, 2, 14), Now));
    }

    [Fact]
    public async Task Given_ClockExactlyAtMidnightUtc_When_HandlingToday_Then_WindowStartsAtThatMoment()
    {
        var midnight = UtcMidnight(2026, 3, 15);
        var setup = Build(midnight);

        var result = await Handle(setup, "today");

        result.IsSuccess.Should().BeTrue();
        result.Value.From.Should().Be(midnight);
        result.Value.To.Should().Be(midnight);
    }

    [Fact]
    public async Task Given_ClockOneSecondBeforeMidnightUtc_When_HandlingToday_Then_WindowStartsAtMidnightOfThatDay()
    {
        var setup = Build(new DateTimeOffset(2026, 3, 15, 23, 59, 59, TimeSpan.Zero));

        var result = await Handle(setup, "today");

        result.IsSuccess.Should().BeTrue();
        result.Value.From.Should().Be(UtcMidnight(2026, 3, 15));
    }

    [Fact]
    public async Task Given_ClockWithOffset_When_HandlingToday_Then_WindowStartsAtMidnightOfTheUtcDay()
    {
        // 01:30 at +03:00 is 22:30 UTC of the day before.
        var setup = Build(new DateTimeOffset(2026, 3, 15, 1, 30, 0, TimeSpan.FromHours(3)));

        var result = await Handle(setup, "today");

        result.IsSuccess.Should().BeTrue();
        result.Value.From.Should().Be(UtcMidnight(2026, 3, 14));
        result.Value.From.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public async Task Given_ThirtyDaysAcrossYearEnd_When_Handling_Then_WindowStartsInThePreviousYear()
    {
        var setup = Build(new DateTimeOffset(2026, 1, 10, 8, 0, 0, TimeSpan.Zero));

        var result = await Handle(setup, "30d");

        result.IsSuccess.Should().BeTrue();
        result.Value.From.Should().Be(UtcMidnight(2025, 12, 12));
    }

    [Theory]
    [InlineData("7D")]
    [InlineData("Today")]
    [InlineData("30D")]
    [InlineData("1d")]
    [InlineData("week")]
    [InlineData(" 7d")]
    [InlineData(" ")]
    public async Task Given_InvalidPeriod_When_Handling_Then_ReturnsInvalidPeriodAndReadsNothing(string period)
    {
        var setup = Build();

        var result = await Handle(setup, period);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Dashboard.InvalidPeriod",
            $"Period '{period}' is not valid; use one of: today, 7d, 30d.",
            ErrorType.Validation));
        setup.Stats.Calls.Should().BeEmpty();
        setup.Runs.PageCount.Should().Be(0);
        setup.Requests.ReadCount.Should().Be(0);
        setup.Health.CheckCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_Counts_When_Handling_Then_MapsEveryNumber()
    {
        var setup = Build();
        setup.Stats.Counts = FullCounts(new ReviewCounts(61, 4.37));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Listings.Should().Be(new DashboardListings(new DashboardListingsByStatus(1, 2, 3, 4, 5, 6), 7, 8));
        result.Value.Members.Should().Be(new DashboardMembers(11, 12, 13, 14));
        result.Value.Reports.Should().Be(new DashboardReports(21, 22, 23, 24, 25));
        result.Value.Messages.Should().Be(new DashboardMessages(31, 32, 33));
        result.Value.Trade.Should().Be(new DashboardTrade(41, 1234.5m, 42, 43, 44, 45, 46));
        result.Value.Payments.Pending.Should().Be(51);
        result.Value.Payments.Succeeded.Should().Be(52);
        result.Value.Payments.Failed.Should().Be(53);
        result.Value.Payments.Collected.Should().Equal(
            new DashboardCollected("eur", 990), new DashboardCollected("ron", 15000));
        result.Value.Reviews.Should().Be(new DashboardReviews(61, 4.37));
    }

    [Fact]
    public async Task Given_CountsCountedEarlier_When_Handling_Then_GeneratedAtIsWhenTheyWereCounted()
    {
        var setup = Build();
        setup.Stats.Counts = FullCounts(new ReviewCounts(0, null));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.GeneratedAt.Should().Be(GeneratedAt);
        result.Value.To.Should().Be(Now);
    }

    [Fact]
    public async Task Given_NoReviews_When_Handling_Then_AverageRatingIsNull()
    {
        var setup = Build();
        setup.Stats.Counts = FullCounts(new ReviewCounts(0, null));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Reviews.Count.Should().Be(0);
        result.Value.Reviews.AverageRating.Should().BeNull();
    }

    [Fact]
    public async Task Given_AverageRatingFromReader_When_Handling_Then_ItIsPassedThroughUnrounded()
    {
        // The rounding to 2 decimals is done by EfDashboardStatsReader (integration tests); the handler does not round.
        var setup = Build();
        setup.Stats.Counts = FullCounts(new ReviewCounts(3, 4.333333));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Reviews.AverageRating.Should().Be(4.333333);
    }

    [Fact]
    public async Task Given_NothingCollected_When_Handling_Then_CollectedIsEmpty()
    {
        var setup = Build();

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Payments.Collected.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoActiveVersionAndNoRun_When_Handling_Then_MlIsEmpty()
    {
        var setup = Build();
        setup.Versions.Items.Add(ModelVersion.CreateBuiltIn(MlModel.Category, 1, Sha, Now.AddDays(-3)).Value);

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Ml.ActiveVersions.Should().BeEmpty();
        result.Value.Ml.LastRetraining.Should().BeNull();
        setup.Runs.PageCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_ActiveVersionsOfBothModels_When_Handling_Then_ListsThemInModelOrder()
    {
        var setup = Build();
        var spamActivatedAt = Now.AddHours(-5);
        var categoryActivatedAt = Now.AddDays(-10);
        setup.Versions.Items.Add(ActiveTrained(MlModel.Spam, 3, spamActivatedAt));
        setup.Versions.Items.Add(ModelVersion.CreateTrained(Trained(MlModel.Spam, 4), NoReasons).Value);
        setup.Versions.Items.Add(ActiveBuiltIn(MlModel.Category, 1, categoryActivatedAt));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Ml.ActiveVersions.Should().Equal(
            new DashboardActiveVersion(MlModel.Category, 1, ModelVersionStatus.BuiltIn, categoryActivatedAt),
            new DashboardActiveVersion(MlModel.Spam, 3, ModelVersionStatus.Accepted, spamActivatedAt));
    }

    [Fact]
    public async Task Given_OnlySpamActive_When_Handling_Then_ListsOnlySpam()
    {
        var setup = Build();
        var activatedAt = Now.AddHours(-1);
        setup.Versions.Items.Add(ActiveTrained(MlModel.Spam, 2, activatedAt));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Ml.ActiveVersions.Should().Equal(
            new DashboardActiveVersion(MlModel.Spam, 2, ModelVersionStatus.Accepted, activatedAt));
    }

    [Fact]
    public async Task Given_RunningRetraining_When_Handling_Then_LastRetrainingHasEveryField()
    {
        var setup = Build();
        var run = RetrainingRun.Queue(AdminId, Now.AddMinutes(-10)).Value;
        run.Start(Now.AddMinutes(-9));
        run.ReportProgress(RetrainingStage.TrainingCategory, 40);
        setup.Runs.Items.Add(run);

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Ml.LastRetraining.Should().Be(new DashboardRetrainingRun(
            run.Id, RetrainingRunStatus.Running, RetrainingStage.TrainingCategory, 40, Now.AddMinutes(-10), null));
    }

    [Fact]
    public async Task Given_SeveralRuns_When_Handling_Then_LastRetrainingIsTheNewestRequest()
    {
        var setup = Build();
        var older = RetrainingRun.Queue(AdminId, Now.AddDays(-2)).Value;
        older.Start(Now.AddDays(-2));
        older.Complete(Now.AddDays(-2).AddMinutes(20));
        var newest = RetrainingRun.Queue(AdminId, Now.AddDays(-1)).Value;
        newest.Start(Now.AddDays(-1));
        newest.Complete(Now.AddDays(-1).AddMinutes(15));
        setup.Runs.Items.Add(older);
        setup.Runs.Items.Add(newest);

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.Ml.LastRetraining.Should().Be(new DashboardRetrainingRun(
            newest.Id, RetrainingRunStatus.Succeeded, newest.Stage, 100, Now.AddDays(-1),
            Now.AddDays(-1).AddMinutes(15)));
        setup.Runs.LastPage.Should().Be(1);
        setup.Runs.LastPageSize.Should().Be(1);
    }

    [Fact]
    public async Task Given_AllChecksHealthy_When_Handling_Then_HealthIsHealthyWithChecksByName()
    {
        var setup = Build();
        setup.Health.Report = Report(("postgres", HealthStatus.Healthy), ("ml-models", HealthStatus.Healthy));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.System.Health.Should().Be(HealthStatus.Healthy);
        result.Value.System.Checks.Should().Equal(
            new DashboardHealthCheck("ml-models", HealthStatus.Healthy),
            new DashboardHealthCheck("postgres", HealthStatus.Healthy));
        setup.Health.CheckCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_OneCheckDegraded_When_Handling_Then_HealthIsDegraded()
    {
        var setup = Build();
        setup.Health.Report = Report(("postgres", HealthStatus.Healthy), ("ml-models", HealthStatus.Degraded));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.System.Health.Should().Be(HealthStatus.Degraded);
        result.Value.System.Checks.Should().Equal(
            new DashboardHealthCheck("ml-models", HealthStatus.Degraded),
            new DashboardHealthCheck("postgres", HealthStatus.Healthy));
    }

    [Fact]
    public async Task Given_OneCheckUnhealthy_When_Handling_Then_HealthIsUnhealthy()
    {
        var setup = Build();
        setup.Health.Report = Report(
            ("postgres", HealthStatus.Unhealthy), ("storage", HealthStatus.Healthy), ("ml-models", HealthStatus.Degraded));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.System.Health.Should().Be(HealthStatus.Unhealthy);
        result.Value.System.Checks.Should().Equal(
            new DashboardHealthCheck("ml-models", HealthStatus.Degraded),
            new DashboardHealthCheck("postgres", HealthStatus.Unhealthy),
            new DashboardHealthCheck("storage", HealthStatus.Healthy));
    }

    [Fact]
    public async Task Given_CheckNamesInDifferentCase_When_Handling_Then_ChecksAreOrderedOrdinally()
    {
        var setup = Build();
        setup.Health.Report = Report(("alpha", HealthStatus.Healthy), ("Zeta", HealthStatus.Healthy));

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.System.Checks.Select(c => c.Name).Should().Equal("Zeta", "alpha");
    }

    [Fact]
    public async Task Given_NoHealthChecks_When_Handling_Then_HealthyWithNoChecks()
    {
        var setup = Build();

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.System.Health.Should().Be(HealthStatus.Healthy);
        result.Value.System.Checks.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoRequests_When_Handling_Then_ErrorRateIsZero()
    {
        var setup = Build();

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.System.RequestsSinceStart.Should().Be(0);
        result.Value.System.ErrorsSinceStart.Should().Be(0);
        result.Value.System.ErrorRate.Should().Be(0d);
        setup.Requests.ReadCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_RequestsAndErrors_When_Handling_Then_ReturnsTotalsAndRate()
    {
        var setup = Build();
        setup.Requests.Totals = new RequestTotals(200, 5);

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.System.RequestsSinceStart.Should().Be(200);
        result.Value.System.ErrorsSinceStart.Should().Be(5);
        result.Value.System.ErrorRate.Should().Be(0.025);
    }

    [Theory]
    [InlineData(3, 1, 0.3333)]
    [InlineData(3, 2, 0.6667)]
    [InlineData(7, 7, 1)]
    [InlineData(10, 0, 0)]
    [InlineData(30000, 1, 0)]
    [InlineData(15000, 1, 0.0001)]
    public async Task Given_RequestTotals_When_Handling_Then_ErrorRateIsRoundedToFourDecimals(
        long requests, long errors, double expected)
    {
        var setup = Build();
        setup.Requests.Totals = new RequestTotals(requests, errors);

        var result = await Handle(setup, "7d");

        result.IsSuccess.Should().BeTrue();
        result.Value.System.ErrorRate.Should().Be(expected);
    }
}
