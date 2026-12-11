using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.Retraining;
using CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRuns;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Retraining;

public sealed class GetRetrainingRunsTests : RetrainingTestBase
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);

    private const string SpamSkipped = "Spam: 1 new examples since the last retraining, at least 2 needed.";

    public static string CountsJson() => new RetrainingExampleCounts(
        new ModelFeedbackCounts(3, 3, 2, 1, new Dictionary<string, int> { ["Notes"] = 1, ["Textbook"] = 2 }, true, null),
        new ModelFeedbackCounts(1, 1, 1, 0, new Dictionary<string, int> { ["spam"] = 1 }, false, SpamSkipped),
        5).ToJson();

    // Five runs, one per status, requested an hour apart except the last two (same RequestedAt: the tie-breaker is Id).
    private static List<RetrainingRun> FiveRuns()
    {
        var succeeded = RetrainingRun.Queue(AdminId, T0).Value;
        succeeded.Start(T0.AddMinutes(1), CountsJson());
        succeeded.Complete(T0.AddMinutes(5));

        var failedBeforeStart = RetrainingRun.Queue(AdminId, T0.AddHours(1)).Value;
        failedBeforeStart.FailBeforeStart("The retraining queue is full.", T0.AddHours(1).AddMinutes(1));

        var interrupted = RetrainingRun.Queue(AdminId, T0.AddHours(2)).Value;
        interrupted.Start(T0.AddHours(2).AddMinutes(1), CountsJson());
        interrupted.Interrupt("The API restarted before the run finished.", T0.AddHours(2).AddMinutes(3));

        var failed = RetrainingRun.Queue(AdminId, T0.AddHours(3)).Value;
        failed.Start(T0.AddHours(3).AddMinutes(1), CountsJson());
        failed.Fail("The Category model has no active version to compare with.", T0.AddHours(3).AddMinutes(2));

        var running = RetrainingRun.Queue(OtherStudentId, T0.AddHours(3)).Value;
        running.Start(T0.AddHours(3).AddMinutes(2), CountsJson());
        running.ReportProgress(RetrainingStage.TrainingCategory, 15);

        return [succeeded, failedBeforeStart, interrupted, failed, running];
    }

    // Newest RequestedAt first, then Id as PostgreSQL orders uuids (like their text).
    private static List<Guid> NewestFirst(IEnumerable<RetrainingRun> runs) =>
        runs.OrderByDescending(r => r.RequestedAt).ThenBy(r => r.Id.ToString(), StringComparer.Ordinal).Select(r => r.Id).ToList();

    private Task<int> RunCountAsync() => QueryDbAsync(db => db.RetrainingRuns.CountAsync());

    [Fact]
    public async Task Given_NoToken_When_GettingRuns_Then_Returns401()
    {
        // Arrange
        await SeedAsync([.. FiveRuns()]);

        // Act
        var response = await Client.GetAsync(RunsUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Auth.Unauthorized");
        (await RunCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_StudentToken_When_GettingRuns_Then_Returns403()
    {
        // Arrange
        await SeedAsync([.. FiveRuns()]);
        AuthenticateAs(OtherStudentId);

        // Act
        var response = await Client.GetAsync(RunsUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Auth.Forbidden");
        (await RunCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_FiveRuns_When_GettingRunsWithoutParameters_Then_Returns200NewestFirstWithTheDefaultPage()
    {
        // Arrange
        var runs = FiveRuns();
        await SeedAsync([.. runs]);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(RunsUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetRetrainingRunsResponse>(Json);
        body!.Items.Select(i => i.Id).Should().Equal(NewestFirst(runs));
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(GetRetrainingRunsQuery.DefaultPage);
        body.PageSize.Should().Be(GetRetrainingRunsQuery.DefaultPageSize);
        body.TotalPages.Should().Be(1);

        var running = runs[4];
        var item = body.Items.Single(i => i.Id == running.Id);
        item.Status.Should().Be(RetrainingRunStatus.Running);
        item.Stage.Should().Be(RetrainingStage.TrainingCategory);
        item.Progress.Should().Be(15);
        item.RequestedBy.Should().Be(OtherStudentId);
        item.RequestedAt.Should().Be(T0.AddHours(3));
        item.StartedAt.Should().Be(T0.AddHours(3).AddMinutes(2));
        item.FinishedAt.Should().BeNull();
        item.Error.Should().BeNull();
        RetrainingExampleCounts.FromJson(item.ExampleCounts!.Value.GetRawText()).Should().BeEquivalentTo(RetrainingExampleCounts.FromJson(CountsJson()));
        item.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, true, null), new RetrainingRunModel(MlModel.Spam, false, SpamSkipped));
        item.Versions.Should().BeNull();

        var failed = body.Items.Single(i => i.Id == runs[1].Id);
        failed.Status.Should().Be(RetrainingRunStatus.Failed);
        failed.Error.Should().Be("The retraining queue is full.");
        failed.Stage.Should().BeNull();
        failed.ExampleCounts.Should().BeNull();
        failed.Models.Should().BeEmpty();
        (await RunCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_FiveRuns_When_GettingThePageTwoOfSizeTwo_Then_ReturnsTheThirdAndFourthNewest()
    {
        // Arrange
        var runs = FiveRuns();
        await SeedAsync([.. runs]);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{RunsUrl}?page=2&pageSize=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetRetrainingRunsResponse>(Json);
        body!.Items.Select(i => i.Id).Should().Equal(NewestFirst(runs).Skip(2).Take(2));
        body.TotalCount.Should().Be(5);
        body.Page.Should().Be(2);
        body.PageSize.Should().Be(2);
        body.TotalPages.Should().Be(3);
        (await RunCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_FiveRuns_When_GettingAPageAfterTheLast_Then_ReturnsNoItemsAndTheRealTotal()
    {
        // Arrange
        await SeedAsync([.. FiveRuns()]);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{RunsUrl}?page=4&pageSize=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetRetrainingRunsResponse>(Json);
        body!.Items.Should().BeEmpty();
        body.TotalCount.Should().Be(5);
        body.TotalPages.Should().Be(3);
        (await RunCountAsync()).Should().Be(5);
    }

    [Fact]
    public async Task Given_NoRuns_When_GettingRuns_Then_ReturnsAnEmptyPage()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{RunsUrl}?pageSize=100");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetRetrainingRunsResponse>(Json);
        body!.Items.Should().BeEmpty();
        body.TotalCount.Should().Be(0);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(100);
        body.TotalPages.Should().Be(0);
        (await RunCountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData("page=0", "Retraining.InvalidPage", "Page must be at least 1.")]
    [InlineData("page=-1&pageSize=0", "Retraining.InvalidPage", "Page must be at least 1.")]
    [InlineData("pageSize=0", "Retraining.InvalidPageSize", "Page size must be between 1 and 100.")]
    [InlineData("pageSize=101", "Retraining.InvalidPageSize", "Page size must be between 1 and 100.")]
    public async Task Given_InvalidPaging_When_GettingRuns_Then_Returns400(string query, string code, string message)
    {
        // Arrange
        await SeedAsync([.. FiveRuns()]);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{RunsUrl}?{query}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be(code);
        problem.Detail.Should().Be(message);
        (await RunCountAsync()).Should().Be(5);
    }
}
