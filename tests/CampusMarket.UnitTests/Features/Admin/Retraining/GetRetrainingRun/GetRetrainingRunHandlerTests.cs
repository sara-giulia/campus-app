using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.Retraining;
using CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRun;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Admin.Retraining.GetRetrainingRun;

public class GetRetrainingRunHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherRunId = new("66666666-6666-6666-6666-666666666666");
    private static readonly string Sha = new('a', 64);
    private static readonly string[] NoReasons = [];
    private static readonly string[] SpamReasons =
        ["V.auc 0.940 < 0.950 (the minimum)", "E.falsePositives 3 > 2 (the active version)"];
    private const string BothTrainedJson =
        "{\"category\":{\"total\":30,\"new\":25,\"train\":24,\"holdout\":6,\"perLabel\":{\"Notes\":30},\"trained\":true}," +
        "\"spam\":{\"total\":28,\"new\":22,\"train\":22,\"holdout\":6,\"perLabel\":{\"not spam\":16,\"spam\":12},\"trained\":true}," +
        "\"feedbackWeight\":5}";
    private const string SpamSkippedJson =
        "{\"category\":{\"total\":30,\"new\":25,\"train\":24,\"holdout\":6,\"perLabel\":{\"Notes\":30},\"trained\":true}," +
        "\"spam\":{\"total\":3,\"new\":3,\"train\":3,\"holdout\":0,\"perLabel\":{\"spam\":3},\"trained\":false," +
        "\"skipReason\":\"Spam: 0 'not spam' examples, at least 5 needed.\"},\"feedbackWeight\":5}";

    private sealed record Setup(
        FakeRetrainingRunRepository Runs, FakeModelVersionRepository Versions, GetRetrainingRunHandler Handler);

    private static Setup Build()
    {
        var runs = new FakeRetrainingRunRepository();
        var versions = new FakeModelVersionRepository();
        return new Setup(runs, versions, new GetRetrainingRunHandler(runs, versions));
    }

    private static RetrainingRun Queued() => RetrainingRun.Queue(AdminId, Now).Value;

    private static RetrainingRun Running(string? counts)
    {
        var run = Queued();
        run.Start(Now.AddMinutes(1), counts);
        return run;
    }

    private static RetrainingRun Succeeded(string? counts)
    {
        var run = Running(counts);
        run.Complete(Now.AddMinutes(20));
        return run;
    }

    private static ModelVersion Trained(
        MlModel model, int version, Guid runId, string[] reasons, ModelSettings? settings = null) =>
        ModelVersion.CreateTrained(
            new TrainedModel(model, version, runId, AdminId, Now.AddMinutes(19), "SdcaMaximumEntropy",
                settings ?? ModelSettings.None, null, 100, 5, Sha, Sha),
            reasons).Value;

    private static Task<Result<RetrainingRunItem>> Handle(Setup setup, Guid runId) =>
        setup.Handler.HandleAsync(new GetRetrainingRunQuery(runId), CancellationToken.None);

    [Fact]
    public async Task Given_UnknownRun_When_Handling_Then_ReturnsRunNotFound()
    {
        var setup = Build();
        setup.Runs.Items.Add(Queued());
        var runId = Guid.NewGuid();

        var result = await Handle(setup, runId);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "Retraining.RunNotFound", $"Retraining run '{runId}' was not found.", ErrorType.NotFound));
    }

    [Fact]
    public async Task Given_QueuedRun_When_Handling_Then_ReturnsItWithoutCountsModelsOrVersions()
    {
        var setup = Build();
        var run = Queued();
        setup.Runs.Items.Add(run);

        var result = await Handle(setup, run.Id);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(run.Id);
        result.Value.Status.Should().Be(RetrainingRunStatus.Queued);
        result.Value.Stage.Should().BeNull();
        result.Value.Progress.Should().Be(0);
        result.Value.RequestedBy.Should().Be(AdminId);
        result.Value.RequestedAt.Should().Be(Now);
        result.Value.StartedAt.Should().BeNull();
        result.Value.FinishedAt.Should().BeNull();
        result.Value.ExampleCounts.Should().BeNull();
        result.Value.Models.Should().BeEmpty();
        result.Value.Versions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RunningRunWithSpamSkipped_When_Handling_Then_ModelsSayWhichWereTrainedAndWhy()
    {
        var setup = Build();
        var run = Running(SpamSkippedJson);
        setup.Runs.Items.Add(run);

        var result = await Handle(setup, run.Id);

        result.Value.Models.Should().Equal(
            new RetrainingRunModel(MlModel.Category, true, null),
            new RetrainingRunModel(MlModel.Spam, false, "Spam: 0 'not spam' examples, at least 5 needed."));
        result.Value.ExampleCounts!.Value.GetProperty("spam").GetProperty("trained").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Given_RunningRunWithVersionsOfItsId_When_Handling_Then_NoVersionsAreShownBeforeItSucceeds()
    {
        var setup = Build();
        var run = Running(BothTrainedJson);
        setup.Runs.Items.Add(run);
        setup.Versions.Items.Add(Trained(MlModel.Category, 2, run.Id, NoReasons));

        var result = await Handle(setup, run.Id);

        result.Value.Versions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_FailedRun_When_Handling_Then_ReturnsTheErrorAndNoVersions()
    {
        var setup = Build();
        var run = Running(BothTrainedJson);
        run.Fail("Out of memory", Now.AddMinutes(5));
        setup.Runs.Items.Add(run);
        setup.Versions.Items.Add(Trained(MlModel.Category, 2, run.Id, NoReasons));

        var result = await Handle(setup, run.Id);

        result.Value.Status.Should().Be(RetrainingRunStatus.Failed);
        result.Value.Error.Should().Be("Out of memory");
        result.Value.FinishedAt.Should().Be(Now.AddMinutes(5));
        result.Value.Versions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_SucceededRun_When_Handling_Then_ReturnsTheVersionsItProducedWithTheGateResult()
    {
        var setup = Build();
        var run = Succeeded(BothTrainedJson);
        setup.Runs.Items.Add(run);
        var settings = new ModelSettings(null, 0.62);
        var category = Trained(MlModel.Category, 3, run.Id, NoReasons, settings);
        var spam = Trained(MlModel.Spam, 2, run.Id, SpamReasons);
        setup.Versions.Items.Add(spam);
        setup.Versions.Items.Add(category);

        var result = await Handle(setup, run.Id);

        result.Value.Status.Should().Be(RetrainingRunStatus.Succeeded);
        result.Value.Progress.Should().Be(100);
        result.Value.Versions!.Select(v => v.Id).Should().Equal(category.Id, spam.Id);
        var categoryItem = result.Value.Versions![0];
        categoryItem.Model.Should().Be(MlModel.Category);
        categoryItem.Version.Should().Be(3);
        categoryItem.Status.Should().Be(ModelVersionStatus.Accepted);
        categoryItem.IsActive.Should().BeFalse();
        categoryItem.Settings.Should().Be(settings);
        categoryItem.GateReasons.Should().BeEmpty();
        var spamItem = result.Value.Versions[1];
        spamItem.Model.Should().Be(MlModel.Spam);
        spamItem.Status.Should().Be(ModelVersionStatus.Rejected);
        spamItem.GateReasons.Should().Equal(SpamReasons);
    }

    [Fact]
    public async Task Given_SucceededRunAndVersionsOfOtherRuns_When_Handling_Then_OnlyItsOwnVersionsAreShown()
    {
        var setup = Build();
        var run = Succeeded(SpamSkippedJson);
        setup.Runs.Items.Add(run);
        var own = Trained(MlModel.Category, 3, run.Id, NoReasons);
        setup.Versions.Items.Add(ModelVersion.CreateBuiltIn(MlModel.Category, 1, Sha, Now.AddDays(-1)).Value);
        setup.Versions.Items.Add(Trained(MlModel.Category, 2, OtherRunId, NoReasons));
        setup.Versions.Items.Add(Trained(MlModel.Spam, 2, OtherRunId, NoReasons));
        setup.Versions.Items.Add(own);

        var result = await Handle(setup, run.Id);

        result.Value.Versions.Should().ContainSingle().Which.Id.Should().Be(own.Id);
        result.Value.Models.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_SucceededRunWhoseVersionWasActivated_When_Handling_Then_TheVersionIsShownActive()
    {
        var setup = Build();
        var run = Succeeded(BothTrainedJson);
        setup.Runs.Items.Add(run);
        var category = Trained(MlModel.Category, 3, run.Id, NoReasons);
        category.Activate(AdminId, Now.AddHours(1));
        setup.Versions.Items.Add(category);

        var result = await Handle(setup, run.Id);

        result.Value.Versions.Should().ContainSingle().Which.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Given_SucceededRunWithoutVersions_When_Handling_Then_VersionsIsEmpty()
    {
        var setup = Build();
        var run = Succeeded(BothTrainedJson);
        setup.Runs.Items.Add(run);

        var result = await Handle(setup, run.Id);

        result.Value.Versions.Should().NotBeNull().And.BeEmpty();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("   ")]
    public async Task Given_CountsThatAreNotJson_When_Handling_Then_CountsAndModelsAreEmpty(string counts)
    {
        var setup = Build();
        var run = Running(counts);
        setup.Runs.Items.Add(run);

        var result = await Handle(setup, run.Id);

        result.Value.ExampleCounts.Should().BeNull();
        result.Value.Models.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_CountsThatAreJsonOfAnotherShape_When_Handling_Then_CountsAreShownButNoModels()
    {
        var setup = Build();
        var run = Running("[1, 2]");
        setup.Runs.Items.Add(run);

        var result = await Handle(setup, run.Id);

        result.Value.ExampleCounts.Should().NotBeNull();
        result.Value.ExampleCounts!.Value.GetArrayLength().Should().Be(2);
        result.Value.Models.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_SucceededRun_When_Handling_Then_TheRepositoriesAreUnchanged()
    {
        var setup = Build();
        var run = Succeeded(BothTrainedJson);
        setup.Runs.Items.Add(run);
        var category = Trained(MlModel.Category, 3, run.Id, NoReasons);
        setup.Versions.Items.Add(category);

        await Handle(setup, run.Id);

        setup.Runs.Items.Should().ContainSingle().Which.Status.Should().Be(RetrainingRunStatus.Succeeded);
        setup.Runs.AddCount.Should().Be(0);
        setup.Versions.Items.Should().ContainSingle().Which.IsActive.Should().BeFalse();
    }
}
