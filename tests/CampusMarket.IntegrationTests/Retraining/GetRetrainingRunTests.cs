using System.Net;
using System.Net.Http.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.Retraining;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Retraining;

public sealed class GetRetrainingRunTests : RetrainingTestBase
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly string Sha = new('b', 64);
    private static readonly string[] SpamReasons = ["V.auc 0.900 < 1.010 (the minimum)"];

    private static ModelVersion Trained(MlModel model, int version, Guid runId, ModelSettings settings, IReadOnlyCollection<string> reasons) =>
        ModelVersion.CreateTrained(new TrainedModel(model, version, runId, AdminId, T0.AddMinutes(1), "SDCA", settings,
            """{"candidate":{}}""", 700, 2, Sha, Sha), reasons).Value;

    private static RetrainingRun Succeeded()
    {
        var run = RetrainingRun.Queue(AdminId, T0).Value;
        run.Start(T0.AddMinutes(1), GetRetrainingRunsTests.CountsJson());
        run.Complete(T0.AddMinutes(4));
        return run;
    }

    private Task<int> RunCountAsync() => QueryDbAsync(db => db.RetrainingRuns.CountAsync());

    [Fact]
    public async Task Given_NoToken_When_GettingARun_Then_Returns401()
    {
        // Arrange
        var run = Succeeded();
        await SeedAsync(run);

        // Act
        var response = await Client.GetAsync($"{RunsUrl}/{run.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Auth.Unauthorized");
        (await RunCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Given_StudentToken_When_GettingARun_Then_Returns403()
    {
        // Arrange
        var run = Succeeded();
        await SeedAsync(run);
        AuthenticateAs(OtherStudentId);

        // Act
        var response = await Client.GetAsync($"{RunsUrl}/{run.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadFromJsonAsync<ProblemResponse>(Json))!.Code.Should().Be("Auth.Forbidden");
        (await RunCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Given_UnknownId_When_GettingARun_Then_Returns404()
    {
        // Arrange
        await SeedAsync(Succeeded());
        AuthenticateAs(AdminId, "Admin");
        var unknown = Guid.NewGuid();

        // Act
        var response = await Client.GetAsync($"{RunsUrl}/{unknown}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Retraining.RunNotFound");
        problem.Detail.Should().Be($"Retraining run '{unknown}' was not found.");
        (await RunCountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Given_ASucceededRun_When_GettingIt_Then_ReturnsTheTrainedAndSkippedModelsAndItsVersions()
    {
        // Arrange
        var run = Succeeded();
        var other = RetrainingRun.Queue(AdminId, T0.AddHours(-1)).Value;
        other.FailBeforeStart("The retraining queue is full.", T0.AddHours(-1));
        var category = Trained(MlModel.Category, 1, run.Id, new ModelSettings(MinConfidence: 0.55), []);
        var spam = Trained(MlModel.Spam, 1, run.Id, new ModelSettings(Threshold: 0.4), SpamReasons);
        var ofAnotherRun = Trained(MlModel.Category, 2, other.Id, ModelSettings.None, []);
        await SeedAsync(run, other, spam, category, ofAnotherRun);
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{RunsUrl}/{run.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<RetrainingRunItem>(Json);
        body!.Id.Should().Be(run.Id);
        body.Status.Should().Be(RetrainingRunStatus.Succeeded);
        body.Progress.Should().Be(100);
        body.StartedAt.Should().Be(T0.AddMinutes(1));
        body.FinishedAt.Should().Be(T0.AddMinutes(4));
        body.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, true, null),
            new RetrainingRunModel(MlModel.Spam, false, "Spam: 1 new examples since the last retraining, at least 2 needed."));
        body.Versions.Should().BeEquivalentTo(new[]
        {
            new RetrainingRunVersion(category.Id, MlModel.Category, 1, ModelVersionStatus.Accepted, false,
                new ModelSettings(MinConfidence: 0.55), []),
            new RetrainingRunVersion(spam.Id, MlModel.Spam, 1, ModelVersionStatus.Rejected, false,
                new ModelSettings(Threshold: 0.4), SpamReasons)
        }, options => options.WithStrictOrdering());
        (await RunCountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Given_AQueuedRun_When_GettingIt_Then_ItHasNoModelsNoCountsAndNoVersions()
    {
        // Arrange: requested now, so the watchdog of the base Factory does not find it stale.
        var run = RetrainingRun.Queue(AdminId, DateTimeOffset.UtcNow).Value;
        await SeedAsync(run, Trained(MlModel.Category, 1, run.Id, ModelSettings.None, []));
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync($"{RunsUrl}/{run.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<RetrainingRunItem>(Json);
        body!.Status.Should().Be(RetrainingRunStatus.Queued);
        body.Stage.Should().BeNull();
        body.Progress.Should().Be(0);
        body.StartedAt.Should().BeNull();
        body.ExampleCounts.Should().BeNull();
        body.Models.Should().BeEmpty();
        body.Versions.Should().BeEmpty();
        (await QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().SingleAsync())).Status.Should().Be(RetrainingRunStatus.Queued);
    }
}
