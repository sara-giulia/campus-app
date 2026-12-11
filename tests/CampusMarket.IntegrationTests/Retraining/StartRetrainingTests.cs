using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Features.Admin.Retraining;
using CampusMarket.Api.Features.Admin.Retraining.StartRetraining;
using CampusMarket.ML.Pipelines;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.IntegrationTests.Retraining;

public sealed class StartRetrainingTests : RetrainingTestBase
{
    private static readonly string[] Stages =
    [
        "Loading (10%)", "TrainingCategory (15%)", "EvaluatingCategory (35%)", "TrainingSpam (50%)",
        "EvaluatingSpam (75%)", "Saving (90%)"
    ];

    private static readonly string[] CategoryOnlyStages =
        ["Loading (10%)", "TrainingCategory (15%)", "EvaluatingCategory (35%)", "Saving (90%)"];

    private static readonly string[] SpamOnlyStages =
        ["Loading (10%)", "TrainingSpam (50%)", "EvaluatingSpam (75%)", "Saving (90%)"];

    private const string NoSpamFeedback =
        "Spam: 0 new examples since the last retraining, at least 2 needed. Spam: 0 'spam' examples, at least 1 needed. "
        + "Spam: 0 'not spam' examples, at least 1 needed.";

    private const string NoCategoryFeedback =
        "Category: 0 new examples since the last retraining, at least 2 needed. Category: 0 examples, at least 2 needed.";

    private static List<TrainingExample> SpamFeedbackWithGoodHoldout() =>
    [
        SpamExample(ListingIn(false, "BANI RAPIZI, SUNA ACUM!!!", Category.Other, 1m,
            "Castig sigur online, suna la 0739 465 387."), true, CreatedAt),
        SpamExample(ListingIn(false, "Castiga 500 lei pe zi de acasa", Category.Other, 5m,
            "Scrie-mi pe whatsapp si iti explic metoda."), true, CreatedAt),
        SpamExample(ListingIn(false, "Calculator Casio fx-991", Category.Electronics, 90m,
            "Functioneaza perfect, cu husa."), false, CreatedAt),
        SpamExample(ListingIn(true, "Halat laborator marimea M", Category.LabEquipment, 35m, null), false, CreatedAt)
    ];

    private Task<List<RetrainingRun>> RunsAsync() =>
        QueryDbAsync(db => db.RetrainingRuns.AsNoTracking().ToListAsync());

    private Task<List<AuditEntry>> AuditAsync() =>
        QueryDbAsync(db => db.Set<AuditEntry>().AsNoTracking().OrderBy(e => e.OccurredAt).ToListAsync());

    private Task<List<ModelVersion>> VersionsOfRunAsync(Guid runId) =>
        QueryDbAsync(db => db.ModelVersions.AsNoTracking().Where(v => v.RunId == runId).OrderBy(v => v.Model).ToListAsync());

    private Task<ModelVersion> ActiveAsync(MlModel model) =>
        QueryDbAsync(db => db.ModelVersions.AsNoTracking().SingleAsync(v => v.Model == model && v.IsActive));

    private Task<int> ExecuteSqlAsync(string sql) => QueryDbAsync(db => db.Database.ExecuteSqlRawAsync(sql));

    // The stages the runner logged for this run, in order ("Loading (10%)", ...).
    private static List<string> StagesOf(CapturingLoggerProvider logs, Guid runId)
    {
        var prefix = $"Retraining run {runId}: ";
        return logs.Entries
            .Where(e => e.Category == RunnerCategory && e.Message.StartsWith(prefix, StringComparison.Ordinal) && e.Message.EndsWith("%).", StringComparison.Ordinal))
            .Select(e => e.Message[prefix.Length..^1])
            .ToList();
    }

    private static RetrainingExampleCounts CountsOf(RetrainingRunItem item) =>
        RetrainingExampleCounts.FromJson(item.ExampleCounts!.Value.GetRawText())!;

    // A copy whose runner waits in GetActiveAsync (the run is Running) until the probe releases it.
    private WebApplicationFactory<Program> BlockedApi(RetrainingProbe probe) =>
        RetrainingApi(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(probe);
            services.RemoveAll<IModelVersionRepository>();
            services.AddScoped<IModelVersionRepository, BlockingModelVersionRepository>();
        }));

    // A copy that dispatches to a fake GitHub (nothing is trained in this process).
    private WebApplicationFactory<Program> GitHubApi(FakeGitHubHandler gitHub, Action<IServiceCollection>? services = null) =>
        RetrainingApi(builder =>
        {
            UseGitHub(builder);
            builder.ConfigureTestServices(s =>
            {
                UseFakeGitHub(s, gitHub);
                services?.Invoke(s);
            });
        });

    [Fact]
    public async Task Given_NoToken_When_StartingRetraining_Then_Returns401AndQueuesNothing()
    {
        // Act
        var response = await Client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(StartUrl);
        (await RunsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_StudentToken_When_StartingRetraining_Then_Returns403AndQueuesNothing()
    {
        // Arrange
        AuthenticateAs(OtherStudentId);

        // Act
        var response = await Client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Forbidden");
        (await RunsAsync()).Should().BeEmpty();
        (await AuditAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_FeedbackForBothModels_When_StartingRetraining_Then_Returns202AndTheRunSavesAnAcceptedAndARejectedVersion()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        // The listing of one example was deleted, so its price is gone (the median price of listings.csv is used).
        await ExecuteSqlAsync("""UPDATE "TrainingExamples" SET "Price" = NULL WHERE "Title" = 'Culegere de probleme de algebra'""");
        var v0Category = await ActiveAsync(MlModel.Category);
        var v0Spam = await ActiveAsync(MlModel.Spam);
        var logs = new CapturingLoggerProvider();
        await using var api = RetrainingApi(logs: logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var runId = (await response.Content.ReadFromJsonAsync<StartRetrainingResponse>(Json))!.RunId;
        response.Headers.Location!.ToString().Should().Be($"/api/v1/admin/ml/retraining/runs/{runId}");

        var run = await WaitForRunAsync(client, runId);
        run.Status.Should().Be(RetrainingRunStatus.Succeeded, run.Error);
        run.Stage.Should().Be(RetrainingStage.Saving);
        run.Progress.Should().Be(100);
        run.RequestedBy.Should().Be(AdminId);
        run.Error.Should().BeNull();
        run.StartedAt.Should().NotBeNull();
        run.FinishedAt.Should().BeOnOrAfter(run.StartedAt!.Value);
        StagesOf(logs, runId).Should().Equal(Stages);
        run.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, true, null), new RetrainingRunModel(MlModel.Spam, true, null));

        var counts = CountsOf(run);
        counts.FeedbackWeight.Should().Be(5);
        counts.Category.Should().BeEquivalentTo(new ModelFeedbackCounts(3, 3, 2, 1,
            new Dictionary<string, int> { ["Notes"] = 1, ["Textbook"] = 2 }, true, null));
        counts.Spam.Should().BeEquivalentTo(new ModelFeedbackCounts(4, 4, 3, 1,
            new Dictionary<string, int> { ["not spam"] = 2, ["spam"] = 2 }, true, null));

        var versions = await VersionsOfRunAsync(runId);
        versions.Select(v => (v.Model, v.Version, v.Status, v.IsActive)).Should().Equal(
            (MlModel.Category, 1, ModelVersionStatus.Accepted, false),
            (MlModel.Spam, 1, ModelVersionStatus.Rejected, false));
        run.Versions!.Select(v => (v.Id, v.Model, v.Status, v.IsActive)).Should().Equal(
            versions.Select(v => (v.Id, v.Model, v.Status, v.IsActive)));

        var category = versions[0];
        category.CreatedBy.Should().Be(AdminId);
        category.CreatedAt.Should().Be(run.StartedAt.Value);
        category.Algorithm.Should().Be(CategoryPipeline.Algorithm);
        category.Settings.Threshold.Should().BeNull();
        category.Settings.MinConfidence.Should().BeInRange(0.30, 0.95);
        category.TrainRowCount.Should().BePositive();
        category.FeedbackRowCount.Should().Be(2);
        category.DatasetSha256.Should().MatchRegex("^[0-9a-f]{64}$");
        category.GateReasonList().Should().BeEmpty();
        run.Versions![0].Settings.Should().Be(category.Settings);
        using (var metrics = JsonDocument.Parse(category.Metrics!))
        {
            var current = metrics.RootElement.GetProperty("current");
            current.GetProperty("versionId").GetGuid().Should().Be(v0Category.Id);
            current.GetProperty("version").GetInt32().Should().Be(0);
            current.GetProperty("evaluation").GetProperty("minConfidence").GetDouble()
                .Should().Be(api.Services.GetRequiredService<IActiveModels>().CategoryMinConfidence);
            metrics.RootElement.GetProperty("candidate").GetProperty("feedbackHoldout").GetProperty("rows").GetInt32().Should().Be(1);
            metrics.RootElement.GetProperty("feedback").GetProperty("feedbackWeight").GetInt32().Should().Be(5);
            metrics.RootElement.GetProperty("feedback").GetProperty("holdoutPercent").GetInt32().Should().Be(HoldoutPercent);
        }

        var artifact = await QueryDbAsync(db => db.ModelArtifacts.AsNoTracking().SingleAsync());
        artifact.VersionId.Should().Be(category.Id);
        ModelArtifact.Sha256Of(artifact.Content).Should().Be(category.ModelSha256);

        var spam = versions[1];
        spam.Algorithm.Should().Be(SpamPipeline.Algorithm);
        spam.Settings.Threshold.Should().BeInRange(0.05, 0.95);
        spam.FeedbackRowCount.Should().Be(3);
        var reason = spam.GateReasonList().Should().ContainSingle().Subject;
        reason.Should().StartWith("V.auc ").And.EndWith(SpamRejectedReasonEnd);
        run.Versions![1].GateReasons.Should().Equal(reason);

        // Nothing is activated: v0 stays active in the database and loaded by the API.
        (await ActiveAsync(MlModel.Category)).Id.Should().Be(v0Category.Id);
        (await ActiveAsync(MlModel.Spam)).Id.Should().Be(v0Spam.Id);
        var loaded = api.Services.GetRequiredService<IActiveModels>();
        loaded.ActiveVersionId(MlModel.Category).Should().Be(v0Category.Id);
        loaded.ActiveVersionId(MlModel.Spam).Should().Be(v0Spam.Id);

        var audit = await AuditAsync();
        audit.Select(e => (e.Action, e.ActorRole, e.ActorId, e.TargetType, e.TargetId)).Should().Equal(
            (AuditAction.ModelRetrainingStarted, AuditActorRole.Admin, (Guid?)AdminId, AuditTargetType.RetrainingRun, runId.ToString()),
            (AuditAction.ModelVersionAccepted, AuditActorRole.System, (Guid?)null, AuditTargetType.ModelVersion, category.Id.ToString()),
            (AuditAction.ModelVersionRejected, AuditActorRole.System, (Guid?)null, AuditTargetType.ModelVersion, spam.Id.ToString()));
        audit[0].Details.Should().Be("Category: 3 new of 3; Spam: 4 new of 4 (not spam 2, spam 2); executor InProcess");
        audit[1].Details.Should().StartWith(
            $"Category v1 accepted by the quality gate (run {runId}, requested by {AdminId}). V.microAccuracy ");
        audit[2].Details.Should().StartWith($"Spam v1 rejected by the quality gate (run {runId}): {reason}. V.auc ");
        audit[1].OccurredAt.Should().BeOnOrAfter(run.StartedAt.Value).And.BeOnOrBefore(run.FinishedAt!.Value);
    }

    [Fact]
    public async Task Given_AcceptedVersionsActivated_When_RetrainingAgain_Then_TheRunComparesWithThemAndCountsOnlyNewExamples()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        // No holdout: every example trains, so the feedback holdout sets of both models are empty.
        await using var api = RetrainingApi(builder =>
        {
            UseGate(builder, categoryPasses: true, spamPasses: true);
            builder.UseSetting("Ml:Retraining:FeedbackHoldoutPercent", "0");
        });
        using var client = AdminClient(api);
        var first = await WaitForRunAsync(client, await StartRunAsync(client));
        first.Status.Should().Be(RetrainingRunStatus.Succeeded, first.Error);
        var firstVersions = await VersionsOfRunAsync(first.Id);
        foreach (var version in firstVersions)
        {
            var activated = await client.PostAsync($"/api/v1/admin/ml/models/{version.Model}/versions/{version.Id}/activate", null);
            activated.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        await SeedFeedbackAsync([.. CategoryFeedback(DateTimeOffset.UtcNow), .. SpamFeedback(DateTimeOffset.UtcNow)]);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var runId = (await response.Content.ReadFromJsonAsync<StartRetrainingResponse>(Json))!.RunId;
        var run = await WaitForRunAsync(client, runId);
        run.Status.Should().Be(RetrainingRunStatus.Succeeded, run.Error);
        CountsOf(run).Category.New.Should().Be(3);
        CountsOf(run).Category.Total.Should().Be(6);
        CountsOf(run).Spam.New.Should().Be(4);

        var versions = await VersionsOfRunAsync(runId);
        versions.Select(v => (v.Model, v.Version, v.Status)).Should().Equal(
            (MlModel.Category, 2, ModelVersionStatus.Accepted), (MlModel.Spam, 2, ModelVersionStatus.Accepted));
        foreach (var version in versions)
        {
            var previous = firstVersions.Single(v => v.Model == version.Model);
            using var metrics = JsonDocument.Parse(version.Metrics!);
            var current = metrics.RootElement.GetProperty("current");
            current.GetProperty("versionId").GetGuid().Should().Be(previous.Id);
            current.GetProperty("version").GetInt32().Should().Be(1);
        }

        // The active versions' own thresholds were used to measure them, not appsettings.
        using (var category = JsonDocument.Parse(versions[0].Metrics!))
            category.RootElement.GetProperty("current").GetProperty("evaluation").GetProperty("minConfidence").GetDouble()
                .Should().Be(firstVersions[0].Settings.MinConfidence!.Value);
        using (var spam = JsonDocument.Parse(versions[1].Metrics!))
            spam.RootElement.GetProperty("current").GetProperty("evaluation").GetProperty("threshold").GetDouble()
                .Should().Be(firstVersions[1].Settings.Threshold!.Value);

        (await ActiveAsync(MlModel.Category)).Id.Should().Be(firstVersions[0].Id);
        api.Services.GetRequiredService<IActiveModels>().ActiveVersionId(MlModel.Category).Should().Be(firstVersions[0].Id);
        (await AuditAsync()).Where(e => e.Action == AuditAction.ModelRetrainingStarted).Select(e => e.Details).Should().Equal(
            "Category: 3 new of 3; Spam: 4 new of 4 (not spam 2, spam 2); executor InProcess",
            "Category: 3 new of 6; Spam: 4 new of 8 (not spam 4, spam 4); executor InProcess");
    }

    [Fact]
    public async Task Given_OnlyCategoryFeedback_When_StartingRetraining_Then_SpamIsSkippedAndOnlyCategoryGetsAVersion()
    {
        // Arrange
        await SeedFeedbackAsync(CategoryFeedback(CreatedAt));
        var logs = new CapturingLoggerProvider();
        await using var api = RetrainingApi(logs: logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var runId = (await response.Content.ReadFromJsonAsync<StartRetrainingResponse>(Json))!.RunId;
        var run = await WaitForRunAsync(client, runId);
        run.Status.Should().Be(RetrainingRunStatus.Succeeded, run.Error);
        run.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, true, null),
            new RetrainingRunModel(MlModel.Spam, false, NoSpamFeedback));
        StagesOf(logs, runId).Should().Equal(CategoryOnlyStages);
        logs.Entries.Should().Contain(e => e.Category == RunnerCategory
                                           && e.Message == $"Retraining run {runId}: Spam skipped: {NoSpamFeedback}");
        CountsOf(run).Spam.Should().BeEquivalentTo(new ModelFeedbackCounts(0, 0, 0, 0, new Dictionary<string, int>(), false, NoSpamFeedback));

        (await VersionsOfRunAsync(runId)).Select(v => (v.Model, v.Status)).Should().Equal((MlModel.Category, ModelVersionStatus.Accepted));
        run.Versions!.Select(v => v.Model).Should().Equal(MlModel.Category);
        (await AuditAsync()).Select(e => e.Action).Should().Equal(AuditAction.ModelRetrainingStarted, AuditAction.ModelVersionAccepted);
        (await AuditAsync())[0].Details.Should().Be("Category: 3 new of 3; Spam: 0 new of 0 (), skipped; executor InProcess");
    }

    [Fact]
    public async Task Given_OnlySpamFeedback_When_StartingRetraining_Then_CategoryIsSkippedAndOnlySpamGetsAVersion()
    {
        // Arrange: the example in the holdout is a good listing, so the holdout has no spam (no AUC there).
        await SeedFeedbackAsync(SpamFeedbackWithGoodHoldout());
        var logs = new CapturingLoggerProvider();
        await using var api = RetrainingApi(logs: logs);
        using var client = AdminClient(api);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var runId = (await response.Content.ReadFromJsonAsync<StartRetrainingResponse>(Json))!.RunId;
        var run = await WaitForRunAsync(client, runId);
        run.Status.Should().Be(RetrainingRunStatus.Succeeded, run.Error);
        run.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, false, NoCategoryFeedback),
            new RetrainingRunModel(MlModel.Spam, true, null));
        StagesOf(logs, runId).Should().Equal(SpamOnlyStages);

        (await VersionsOfRunAsync(runId)).Select(v => (v.Model, v.Status)).Should().Equal((MlModel.Spam, ModelVersionStatus.Rejected));
        (await QueryDbAsync(db => db.ModelArtifacts.CountAsync())).Should().Be(0);
        (await AuditAsync()).Select(e => e.Action).Should().Equal(AuditAction.ModelRetrainingStarted, AuditAction.ModelVersionRejected);
        (await AuditAsync())[0].Details.Should().Be("Category: 0 new of 0, skipped; Spam: 4 new of 4 (not spam 2, spam 2); executor InProcess");
    }

    [Fact]
    public async Task Given_NoModelHasEnoughFeedback_When_StartingRetraining_Then_Returns400AndQueuesNothing()
    {
        // Arrange
        await using var api = RetrainingApi();
        using var client = AdminClient(api);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem.Should().Be(new Error("Retraining.NotEnoughExamples",
            $"No model has enough feedback to be retrained. {NoCategoryFeedback} {NoSpamFeedback}", ErrorType.Validation));
        (await RunsAsync()).Should().BeEmpty();
        (await AuditAsync()).Should().BeEmpty();
        (await QueryDbAsync(db => db.ModelVersions.CountAsync())).Should().Be(2);
    }

    [Fact]
    public async Task Given_ARunIsTraining_When_StartingAnother_Then_Returns409WithItsIdAndQueuesNothing()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var probe = new RetrainingProbe();
        await using var api = BlockedApi(probe);
        using var client = AdminClient(api);
        probe.Block();
        var openRunId = await StartRunAsync(client);
        await probe.Reached.WaitAsync(TimeSpan.FromSeconds(30));

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem.Should().Be(new Error("Retraining.AlreadyRunning",
            $"Retraining run '{openRunId}' is still queued or running; wait for it to finish.", ErrorType.Conflict));
        var open = (await RunsAsync()).Should().ContainSingle().Subject;
        open.Id.Should().Be(openRunId);
        open.Status.Should().Be(RetrainingRunStatus.Running);
        (await AuditAsync()).Should().ContainSingle(e => e.Action == AuditAction.ModelRetrainingStarted);
    }

    [Fact]
    public async Task Given_AnotherRunSavedAfterTheCheck_When_StartingRetraining_Then_TheOpenRunIndexGives409()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var gitHub = new FakeGitHubHandler();
        var faults = new RetrainingRunFaults();
        await using var api = GitHubApi(gitHub, services =>
        {
            services.AddSingleton(faults);
            services.RemoveAll<IRetrainingRunRepository>();
            services.AddScoped<IRetrainingRunRepository, FaultyRetrainingRunRepository>();
        });
        using var client = AdminClient(api);
        var other = RetrainingRun.Queue(OtherStudentId, DateTimeOffset.UtcNow).Value;
        await SeedAsync(other);
        // The other Admin's run is saved, but this request's check does not see it.
        faults.HideOpenRun = true;

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem.Should().Be(new Error("Retraining.AlreadyRunning",
            "Another retraining run was started at the same moment; wait for it to finish.", ErrorType.Conflict));
        (await RunsAsync()).Select(r => r.Id).Should().Equal(other.Id);
        (await AuditAsync()).Should().BeEmpty();
        gitHub.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AQueuedRunOlderThanTheTimeout_When_StartingRetraining_Then_ItIsFailedAndANewRunIsQueued()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        var gitHub = new FakeGitHubHandler();
        await using var api = GitHubApi(gitHub);
        using var client = AdminClient(api);
        var stale = RetrainingRun.Queue(AdminId, DateTimeOffset.UtcNow.AddMinutes(-16)).Value;
        await SeedAsync(stale);
        var before = DateTimeOffset.UtcNow;

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var runId = (await response.Content.ReadFromJsonAsync<StartRetrainingResponse>(Json))!.RunId;
        var runs = await RunsAsync();
        var failed = runs.Single(r => r.Id == stale.Id);
        failed.Status.Should().Be(RetrainingRunStatus.Failed);
        failed.Error.Should().Be(RetrainingRun.QueuedTooLongMessage(TimeSpan.FromMinutes(15)));
        failed.StartedAt.Should().BeNull();
        failed.FinishedAt.Should().BeOnOrAfter(before.ToMicroseconds()).And.BeOnOrBefore(DateTimeOffset.UtcNow);
        runs.Single(r => r.Id == runId).Status.Should().Be(RetrainingRunStatus.Queued);
        gitHub.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task Given_RetrainingSwitchedOff_When_StartingRetraining_Then_Returns503AndQueuesNothing()
    {
        // Arrange
        await SeedFeedbackAsync([.. CategoryFeedback(CreatedAt), .. SpamFeedback(CreatedAt)]);
        await using var api = RetrainingApi(builder => builder.UseSetting("Ml:Retraining:Enabled", "false"));
        using var client = AdminClient(api);

        // Act
        var response = await client.PostAsync(StartUrl, null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem.Should().Be(new Error("Retraining.Disabled",
            "Retraining is switched off on this server (Ml:Retraining:Enabled).", ErrorType.Unavailable));
        (await RunsAsync()).Should().BeEmpty();
        (await AuditAsync()).Should().BeEmpty();
    }
}
