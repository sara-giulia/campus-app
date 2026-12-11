using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.Retraining;
using CampusMarket.Api.Infrastructure.ML.Retraining;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CampusMarket.IntegrationTests.Retraining;

// How a run ends when something goes wrong, run by the in-process worker. The database is changed after the copy
// started (ModelVersionStartup would repair it at start), so the runner meets the state the test made.
public sealed class RetrainingRunnerTests : RetrainingTestBase
{
    private WebApplicationFactory<Program> BlockedApi(
        RetrainingProbe probe, CapturingLoggerProvider? logs = null, Action<IWebHostBuilder>? configure = null) =>
        RetrainingApi(builder =>
        {
            configure?.Invoke(builder);
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(probe);
                services.RemoveAll<IModelVersionRepository>();
                services.AddScoped<IModelVersionRepository, BlockingModelVersionRepository>();
            });
        }, logs);

    private const string NoCategoryFeedback =
        "Category: 0 new examples since the last retraining, at least 2 needed. Category: 0 examples, at least 2 needed.";

    private Task<int> ExecuteSqlAsync(string sql) => QueryDbAsync(db => db.Database.ExecuteSqlRawAsync(sql));

    private Task<RetrainingRun?> RunOrNullAsync(Guid id) =>
        QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id));

    private Task<int> VersionCountAsync() => QueryDbAsync(db => db.ModelVersions.CountAsync());

    // Created now, so the examples are newer than every seeded version (they count as new feedback).
    private async Task SeedBothFeedbackAsync() =>
        await SeedFeedbackAsync([.. CategoryFeedback(DateTimeOffset.UtcNow), .. SpamFeedback(DateTimeOffset.UtcNow)]);

    // Only this version of the model is active (the others are deactivated first: one active version per model).
    private async Task ActivateOnlyAsync(MlModel model, Guid versionId)
    {
        await ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "IsActive" = false WHERE "Model" = '{model}'""");
        await ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "IsActive" = true WHERE "Id" = '{versionId}'""");
    }

    private static async Task WaitForLogAsync(CapturingLoggerProvider logs, string message)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(30);
        while (!logs.Entries.Any(e => e.Message == message))
        {
            if (DateTimeOffset.UtcNow > until)
                throw new TimeoutException($"No log entry '{message}' within 30 s.");
            await Task.Delay(50);
        }
    }

    [Fact]
    public async Task Given_TheCategoryModelHasNoActiveVersion_When_TheRunStarts_Then_ItFailsWithTheReasonAndSavesNoVersion()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        await using var api = RetrainingApi();
        using var client = AdminClient(api);
        await ExecuteSqlAsync("""UPDATE "ModelVersions" SET "IsActive" = false WHERE "Model" = 'Category'""");

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("The Category model has no active version to compare with.");
        run.StartedAt.Should().NotBeNull();
        (await VersionCountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Given_TheActiveBuiltInVersionIsNotTheShippedFile_When_TheRunStarts_Then_ItFails()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        await using var api = RetrainingApi();
        using var client = AdminClient(api);
        await ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "ModelSha256" = '{TestModelVersions.StaleSha}' WHERE "Model" = 'Category'""");

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("The shipped model file of Category is not the one of v0 any more (SHA-256 differs).");
        (await VersionCountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Given_TheShippedModelFileIsMissing_When_TheRunStarts_Then_ItFails()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        var emptyModels = Path.Combine(Path.GetTempPath(), $"campusmarket-no-models-{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyModels);
        try
        {
            await using var api = RetrainingApi(builder => builder.UseSetting("Ml:ModelsPath", emptyModels));
            using var client = AdminClient(api);

            // Act
            var run = await WaitForRunAsync(client, await StartRunAsync(client));

            // Assert
            run.Status.Should().Be(RetrainingRunStatus.Failed);
            run.Error.Should().Be("The shipped model file category-classification.zip is missing.");
            (await VersionCountAsync()).Should().Be(2);
        }
        finally
        {
            Directory.Delete(emptyModels, recursive: true);
        }
    }

    [Fact]
    public async Task Given_TheActiveAcceptedVersionHasNoArtifact_When_TheRunStarts_Then_ItFails()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        await using var api = RetrainingApi();
        using var client = AdminClient(api);
        var accepted = TestModelVersions.Accepted(MlModel.Category, 1, TestModelVersions.ShippedBytes(MlModel.Category), ModelSettings.None);
        await SeedAsync(accepted);
        await ActivateOnlyAsync(MlModel.Category, accepted.Id);

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("v1 of Category has no stored model.");
        (await VersionCountAsync()).Should().Be(3);
    }

    [Fact]
    public async Task Given_TheActiveAcceptedArtifactDoesNotMatchItsSha_When_TheRunStarts_Then_ItFails()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        await using var api = RetrainingApi();
        using var client = AdminClient(api);
        var content = TestModelVersions.ShippedBytes(MlModel.Spam);
        var accepted = TestModelVersions.Accepted(MlModel.Spam, 1, content, ModelSettings.None);
        await SeedAsync(accepted, TestModelVersions.ArtifactOf(accepted, content));
        await ActivateOnlyAsync(MlModel.Spam, accepted.Id);
        await ExecuteSqlAsync($"""UPDATE "ModelVersions" SET "ModelSha256" = '{TestModelVersions.StaleSha}' WHERE "Id" = '{accepted.Id}'""");

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("The stored model of v1 of Spam does not match its SHA-256.");
        (await VersionCountAsync()).Should().Be(3);
    }

    [Fact]
    public async Task Given_TheActiveVersionIsRejected_When_TheRunStarts_Then_ItFails()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        await using var api = RetrainingApi();
        using var client = AdminClient(api);
        var rejected = TestModelVersions.Rejected(MlModel.Category, 1);
        await SeedAsync(rejected);
        await ActivateOnlyAsync(MlModel.Category, rejected.Id);

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("A rejected version has no model to load.");
        (await VersionCountAsync()).Should().Be(3);
    }

    [Fact]
    public async Task Given_TheVersionNumbersAreExhausted_When_TheRunSaves_Then_ItFailsAndSavesNothing()
    {
        // Arrange
        await SeedFeedbackAsync(CategoryFeedback(DateTimeOffset.UtcNow));
        await using var api = RetrainingApi();
        using var client = AdminClient(api);
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var last = ModelVersion.CreateTrained(new TrainedModel(MlModel.Category, int.MaxValue, TestModelVersions.RunId,
            AdminId, CreatedAt, "SDCA", new ModelSettings(MinConfidence: 0.6), null, 700, 2, new string('d', 64),
            ModelArtifact.Sha256Of(content)), []).Value;
        await SeedAsync(last, TestModelVersions.ArtifactOf(last, content));
        await ActivateOnlyAsync(MlModel.Category, last.Id);

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("The version number must not be negative.");
        (await VersionCountAsync()).Should().Be(3);
        (await QueryDbAsync(db => db.ModelArtifacts.CountAsync())).Should().Be(1);
    }

    [Fact]
    public async Task Given_TheActiveCategoryModelGivesNoScores_When_RetrainingIsMeasured_Then_ItsConfidenceCountsAsZero()
    {
        // Arrange: no holdout either, so the feedback holdout set is empty.
        await SeedFeedbackAsync(CategoryFeedback(DateTimeOffset.UtcNow));
        await using var api = RetrainingApi(builder => builder.UseSetting("Ml:Retraining:FeedbackHoldoutPercent", "0"));
        using var client = AdminClient(api);
        var content = TestMlModels.CategoryWithEmptyScore();
        var noScores = TestModelVersions.Accepted(MlModel.Category, 1, content, new ModelSettings(MinConfidence: 0.6));
        await SeedAsync(noScores, TestModelVersions.ArtifactOf(noScores, content));
        await ActivateOnlyAsync(MlModel.Category, noScores.Id);

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        run.Status.Should().Be(RetrainingRunStatus.Succeeded, run.Error);
        var version = await QueryDbAsync(db => db.ModelVersions.AsNoTracking().SingleAsync(v => v.RunId == run.Id));
        using var metrics = JsonDocument.Parse(version.Metrics!);
        var validation = metrics.RootElement.GetProperty("current").GetProperty("evaluation").GetProperty("validation");
        validation.GetProperty("coverageAtMinConfidence").GetDouble().Should().Be(0);
        validation.GetProperty("rows").GetInt32().Should().BePositive();
        var holdout = metrics.RootElement.GetProperty("candidate").GetProperty("feedbackHoldout");
        holdout.GetProperty("rows").GetInt32().Should().Be(0);
        holdout.GetProperty("microAccuracy").GetDouble().Should().Be(0);
        version.FeedbackRowCount.Should().Be(3);
    }

    [Fact]
    public async Task Given_AValidationPartWithoutSpam_When_RetrainingSpam_Then_SpamIsSkippedAndTheRunFails()
    {
        // Arrange: only three spam patterns, so DatasetSplit sends all of them to train (no AUC on validation).
        await SeedFeedbackAsync(SpamFeedback(DateTimeOffset.UtcNow));
        await using var api = RetrainingApi(builder => builder.UseSetting("Ml:Retraining:DataPath", DataPath("FewSpamPatterns")));
        using var client = AdminClient(api);

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        const string spamProblem = "Spam: 0 'spam' rows in the validation data, at least 1 needed.";
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("No model can be retrained any more: " + NoCategoryFeedback + " " + spamProblem);
        run.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, false, NoCategoryFeedback),
            new RetrainingRunModel(MlModel.Spam, false, spamProblem));
        run.StartedAt.Should().NotBeNull();
        (await VersionCountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Given_ATrainingSetWithOnlySpam_When_Retraining_Then_BothModelsAreSkippedInsteadOfHanging()
    {
        // Arrange: listings.csv has only spam rows. The only "Notes" example is in the holdout, so the Category train
        // set has one category: before the data check its fit never returned. One price is missing (no median).
        await SeedBothFeedbackAsync();
        await ExecuteSqlAsync("""UPDATE "TrainingExamples" SET "Price" = NULL WHERE "Title" = 'Halat laborator marimea M'""");
        var logs = new CapturingLoggerProvider();
        await using var api = RetrainingApi(builder => builder.UseSetting("Ml:Retraining:DataPath", DataPath("SpamOnly")), logs);
        using var client = AdminClient(api);

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        const string categoryProblem = "Category: 1 categories in the training data, at least 2 needed. "
                                       + "Category: 0 listings that are not spam in the validation data, at least 1 needed.";
        const string spamProblem = "Spam: 0 'not spam' rows in the validation data, at least 1 needed.";
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be($"No model can be retrained any more: {categoryProblem} {spamProblem}");
        run.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, false, categoryProblem),
            new RetrainingRunModel(MlModel.Spam, false, spamProblem));
        var counts = RetrainingExampleCounts.FromJson(run.ExampleCounts!.Value.GetRawText())!;
        counts.Category.New.Should().Be(3);
        counts.Spam.New.Should().Be(4);
        logs.Entries.Should().NotContain(e => e.Category == RunnerCategory && e.Message.Contains("TrainingCategory", StringComparison.Ordinal));
        (await VersionCountAsync()).Should().Be(2);
    }
    [Fact]
    public async Task Given_TheDatabaseCancelsACommandWhileTheRunIsQueued_When_TheRunStarts_Then_ItFailsBeforeStarting()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        var probe = new RetrainingProbe();
        await using var api = BlockedApi(probe);
        using var client = AdminClient(api);
        // Calls 1 and 2 are the start handler's; call 3 is the runner's first, before the run is Running.
        probe.ThrowFrom(3, new OperationCanceledException("The command was cancelled by the server."));

        // Act
        var run = await WaitForRunAsync(client, await StartRunAsync(client));

        // Assert
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("OperationCanceledException: The command was cancelled by the server.");
        run.StartedAt.Should().BeNull();
        run.ExampleCounts.Should().BeNull();
    }

    [Fact]
    public async Task Given_AFailureWhileTheRunIsRunning_When_TheRunnerRecordsIt_Then_TheRunIsFailed()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        var probe = new RetrainingProbe();
        await using var api = BlockedApi(probe);
        using var client = AdminClient(api);
        probe.Block();
        var runId = await StartRunAsync(client);
        await probe.Reached.WaitAsync(TimeSpan.FromSeconds(30));

        // Act
        probe.Throw(new InvalidOperationException("The database connection was lost."));

        // Assert
        var run = await WaitForRunAsync(client, runId);
        run.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("The database connection was lost.");
        run.Stage.Should().Be(RetrainingStage.Loading);
        (await VersionCountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Given_TheRunWasClosedMeanwhile_When_TheRunnerFails_Then_TheRunKeepsItsState()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        var probe = new RetrainingProbe();
        var logs = new CapturingLoggerProvider();
        await using var api = BlockedApi(probe, logs);
        using var client = AdminClient(api);
        probe.Block();
        var runId = await StartRunAsync(client);
        await probe.Reached.WaitAsync(TimeSpan.FromSeconds(30));
        await ExecuteSqlAsync($"""UPDATE "RetrainingRuns" SET "Status" = 'Failed', "Error" = 'Closed by hand.' WHERE "Id" = '{runId}'""");

        // Act
        probe.Throw(new InvalidOperationException("The database connection was lost."));

        // Assert
        await WaitForLogAsync(logs, $"Retraining run {runId} failed.");
        var run = await RunOrNullAsync(runId);
        run!.Status.Should().Be(RetrainingRunStatus.Failed);
        run.Error.Should().Be("Closed by hand.");
        run.FinishedAt.Should().BeNull();
    }

    [Fact]
    public async Task Given_TheRunWasDeletedMeanwhile_When_TheRunnerFails_Then_NothingIsRecreated()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        var probe = new RetrainingProbe();
        var logs = new CapturingLoggerProvider();
        await using var api = BlockedApi(probe, logs);
        using var client = AdminClient(api);
        probe.Block();
        var runId = await StartRunAsync(client);
        await probe.Reached.WaitAsync(TimeSpan.FromSeconds(30));
        await ExecuteSqlAsync($"""DELETE FROM "RetrainingRuns" WHERE "Id" = '{runId}'""");

        // Act
        probe.Throw(new InvalidOperationException("The database connection was lost."));

        // Assert
        await WaitForLogAsync(logs, $"Retraining run {runId} failed.");
        (await RunOrNullAsync(runId)).Should().BeNull();
        logs.Entries.Should().NotContain(e => e.Message == $"Retraining run {runId} could not be recorded.");
    }

    [Fact]
    public async Task Given_ARunTraining_When_TheApiStops_Then_TheRunIsInterrupted()
    {
        // Arrange
        await SeedBothFeedbackAsync();
        var probe = new RetrainingProbe();
        var logs = new CapturingLoggerProvider();
        var api = BlockedApi(probe, logs);
        Guid runId;
        using (var client = AdminClient(api))
        {
            probe.Block();
            runId = await StartRunAsync(client);
            await probe.Reached.WaitAsync(TimeSpan.FromSeconds(30));
        }

        // Act
        await api.DisposeAsync();

        // Assert
        var run = await RunOrNullAsync(runId);
        run!.Status.Should().Be(RetrainingRunStatus.Interrupted);
        run.Error.Should().Be(RetrainingRunner.InterruptedByStopMessage);
        run.FinishedAt.Should().NotBeNull();
        logs.Entries.Should().Contain(e => e.Category == RunnerCategory && e.Level == LogLevel.Warning
                                           && e.Message == $"Retraining run {runId} was stopped with the host.");
    }

    [Fact]
    public async Task Given_ARunWaitsInTheQueue_When_AnotherRunIsStarted_Then_TheQueueIsFullAndTheNewRunIsFailed()
    {
        // Arrange: the worker is busy with run 1; run 2 waits in the queue (capacity 1). Both are closed by hand, so
        // the start handler sees no open run.
        await SeedBothFeedbackAsync();
        var probe = new RetrainingProbe();
        var logs = new CapturingLoggerProvider();
        await using var api = BlockedApi(probe, logs);
        using var client = AdminClient(api);
        probe.Block();
        var first = await StartRunAsync(client);
        await probe.Reached.WaitAsync(TimeSpan.FromSeconds(30));
        await ExecuteSqlAsync($"""UPDATE "RetrainingRuns" SET "Status" = 'Failed' WHERE "Id" = '{first}'""");
        var second = await StartRunAsync(client);
        await ExecuteSqlAsync($"""UPDATE "RetrainingRuns" SET "Status" = 'Failed' WHERE "Id" = '{second}'""");

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Retraining.DispatchFailed");
        problem.Detail.Should().Be("The retraining queue is full.");
        var third = await QueryDbAsync(db => db.RetrainingRuns.AsNoTracking()
            .SingleAsync(r => r.Id != first && r.Id != second));
        third.Status.Should().Be(RetrainingRunStatus.Failed);
        third.Error.Should().Be("The retraining queue is full.");

        // When the worker is free again it finds run 2 no longer Queued and does nothing with it.
        probe.Throw(new InvalidOperationException("The database connection was lost."));
        await WaitForLogAsync(logs, $"Retraining run {second} was not started: it is Failed (expected Queued).");
        (await RunOrNullAsync(second))!.StartedAt.Should().BeNull();
    }
}
