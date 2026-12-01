using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.Retraining;
using CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRuns;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Admin.Retraining.GetRetrainingRuns;

public class GetRetrainingRunsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private const string CountsJson =
        "{\"category\":{\"total\":30,\"new\":25,\"train\":24,\"holdout\":6,\"perLabel\":{\"Notes\":30},\"trained\":true}," +
        "\"spam\":{\"total\":3,\"new\":3,\"train\":3,\"holdout\":0,\"perLabel\":{\"spam\":3},\"trained\":false," +
        "\"skipReason\":\"Spam: 0 'not spam' examples, at least 5 needed.\"},\"feedbackWeight\":5}";

    private static RetrainingRun Run(DateTimeOffset requestedAt) => RetrainingRun.Queue(AdminId, requestedAt).Value;

    private static (FakeRetrainingRunRepository Runs, GetRetrainingRunsHandler Handler) Build(params RetrainingRun[] runs)
    {
        var repository = new FakeRetrainingRunRepository();
        repository.Items.AddRange(runs);
        return (repository, new GetRetrainingRunsHandler(repository));
    }

    private static RetrainingRun[] FiveRuns() =>
    [
        Run(Now.AddHours(1)), Run(Now.AddHours(4)), Run(Now), Run(Now.AddHours(3)), Run(Now.AddHours(2))
    ];

    [Fact]
    public async Task Given_NoRuns_When_HandlingTheDefaultQuery_Then_ReturnsAnEmptyFirstPage()
    {
        var (runs, handler) = Build();

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
        result.Value.Page.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
        result.Value.TotalPages.Should().Be(0);
        runs.LastPage.Should().Be(1);
        runs.LastPageSize.Should().Be(20);
    }

    [Fact]
    public async Task Given_RunsSeededOutOfOrder_When_Handling_Then_ReturnsThemNewestFirst()
    {
        var seeded = FiveRuns();
        var (_, handler) = Build(seeded);
        var expected = seeded.OrderByDescending(r => r.RequestedAt).Select(r => r.Id).ToList();

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(), CancellationToken.None);

        result.Value.Items.Select(i => i.Id).Should().Equal(expected);
        result.Value.TotalCount.Should().Be(5);
        result.Value.TotalPages.Should().Be(1);
    }

    [Fact]
    public async Task Given_TwoRunsAtTheSameTime_When_Handling_Then_TheyAreOrderedById()
    {
        var first = Run(Now);
        var second = Run(Now);
        var (_, handler) = Build(first, second);

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(), CancellationToken.None);

        result.Value.Items.Should().BeInAscendingOrder(i => i.Id);
    }

    [Fact]
    public async Task Given_FiveRuns_When_RequestingPageTwoOfSizeTwo_Then_ReturnsTheMiddleTwoAndThreePages()
    {
        var seeded = FiveRuns();
        var (runs, handler) = Build(seeded);
        var expected = seeded.OrderByDescending(r => r.RequestedAt).Skip(2).Take(2).Select(r => r.Id).ToList();

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(2, 2), CancellationToken.None);

        result.Value.Items.Select(i => i.Id).Should().Equal(expected);
        result.Value.TotalCount.Should().Be(5);
        result.Value.Page.Should().Be(2);
        result.Value.PageSize.Should().Be(2);
        result.Value.TotalPages.Should().Be(3);
        runs.LastPage.Should().Be(2);
        runs.LastPageSize.Should().Be(2);
    }

    [Fact]
    public async Task Given_FourRuns_When_RequestingPagesOfTwo_Then_ThereAreExactlyTwoPages()
    {
        var (_, handler) = Build(Run(Now), Run(Now.AddHours(1)), Run(Now.AddHours(2)), Run(Now.AddHours(3)));

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(1, 2), CancellationToken.None);

        result.Value.TotalPages.Should().Be(2);
        result.Value.Items.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(GetRetrainingRunsQuery.MaxPageSize)]
    public async Task Given_PageSizeAtTheLimits_When_Handling_Then_Succeeds(int pageSize)
    {
        var (_, handler) = Build(Run(Now), Run(Now.AddHours(1)));

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(1, pageSize), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PageSize.Should().Be(pageSize);
    }

    [Fact]
    public async Task Given_PageBeyondTheLast_When_Handling_Then_ReturnsNoItemsButTheTotal()
    {
        var (_, handler) = Build(Run(Now), Run(Now.AddHours(1)));

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(5, 2), CancellationToken.None);

        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(2);
        result.Value.TotalPages.Should().Be(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Given_PageBelowOne_When_Handling_Then_ReturnsInvalidPageAndReadsNothing(int page)
    {
        var (runs, handler) = Build(Run(Now));

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(page, 20), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("Retraining.InvalidPage", "Page must be at least 1.", ErrorType.Validation));
        runs.PageCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task Given_PageSizeOutsideTheLimits_When_Handling_Then_ReturnsInvalidPageSizeAndReadsNothing(int pageSize)
    {
        var (runs, handler) = Build(Run(Now));

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(1, pageSize), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Retraining.InvalidPageSize", "Page size must be between 1 and 100.", ErrorType.Validation));
        runs.PageCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidPageAndPageSize_When_Handling_Then_ThePageIsCheckedFirst()
    {
        var (_, handler) = Build();

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(0, 0), CancellationToken.None);

        result.Error.Code.Should().Be("Retraining.InvalidPage");
    }

    [Fact]
    public async Task Given_RunningRunWithCounts_When_Handling_Then_TheItemHasEveryFieldAndNoVersions()
    {
        var run = Run(Now);
        run.Start(Now.AddMinutes(1), CountsJson);
        run.ReportProgress(RetrainingStage.TrainingSpam, 40);
        var (_, handler) = Build(run);

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(), CancellationToken.None);

        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Id.Should().Be(run.Id);
        item.Status.Should().Be(RetrainingRunStatus.Running);
        item.Stage.Should().Be(RetrainingStage.TrainingSpam);
        item.Progress.Should().Be(40);
        item.RequestedBy.Should().Be(AdminId);
        item.RequestedAt.Should().Be(Now);
        item.StartedAt.Should().Be(Now.AddMinutes(1));
        item.FinishedAt.Should().BeNull();
        item.Error.Should().BeNull();
        item.ExampleCounts.Should().NotBeNull();
        item.ExampleCounts!.Value.GetProperty("feedbackWeight").GetInt32().Should().Be(5);
        item.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, true, null),
            new RetrainingRunModel(MlModel.Spam, false, "Spam: 0 'not spam' examples, at least 5 needed."));
        item.Versions.Should().BeNull();
    }

    [Fact]
    public async Task Given_QueuedRun_When_Handling_Then_ItHasNoCountsAndNoModels()
    {
        var (_, handler) = Build(Run(Now));

        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(), CancellationToken.None);

        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Status.Should().Be(RetrainingRunStatus.Queued);
        item.ExampleCounts.Should().BeNull();
        item.Models.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_Runs_When_Handling_Then_TheRepositoryIsUnchanged()
    {
        var seeded = FiveRuns();
        var (runs, handler) = Build(seeded);

        await handler.HandleAsync(new GetRetrainingRunsQuery(), CancellationToken.None);

        runs.Items.Should().Equal(seeded);
        runs.AddCount.Should().Be(0);
        seeded.Should().OnlyContain(r => r.Status == RetrainingRunStatus.Queued);
    }
}
