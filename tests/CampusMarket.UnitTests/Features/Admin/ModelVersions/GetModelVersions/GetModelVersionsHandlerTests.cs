using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.ModelVersions.GetModelVersions;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Admin.ModelVersions.GetModelVersions;

public class GetModelVersionsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid RunId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly string ModelSha = new('a', 64);
    private static readonly string DatasetSha = new('b', 64);
    private static readonly string[] NoReasons = [];
    private static readonly string[] TwoReasons = ["F1 too low", "Recall too low"];

    private static TrainedModel Trained(MlModel model, int version, string? metrics = "{\"f1\":0.91}") => new(
        model, version, RunId, AdminId, Now.AddDays(version), "SdcaMaximumEntropy",
        new ModelSettings(MinConfidence: 0.55), metrics, 1200, 35, DatasetSha, ModelSha);

    private static ModelVersion BuiltIn(MlModel model, int version) =>
        ModelVersion.CreateBuiltIn(model, version, ModelSha, Now).Value;

    private static ModelVersion Accepted(MlModel model, int version, string? metrics = "{\"f1\":0.91}") =>
        ModelVersion.CreateTrained(Trained(model, version, metrics), NoReasons).Value;

    [Theory]
    [InlineData("Price")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Given_UnknownModel_When_Handling_Then_ReturnsUnknownModel(string? model)
    {
        var versions = new FakeModelVersionRepository();
        versions.Add(BuiltIn(MlModel.Category, 1));
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        var result = await handler.HandleAsync(new GetModelVersionsQuery(model!), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.UnknownModel", $"There is no versioned model '{model}'. Use Category or Spam.",
            ErrorType.NotFound));
        versions.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task Given_ModelWithoutVersions_When_Handling_Then_ReturnsEmptyHistory()
    {
        var versions = new FakeModelVersionRepository();
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Spam"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Model.Should().Be(MlModel.Spam);
        result.Value.ActiveVersionId.Should().BeNull();
        result.Value.LoadedVersionId.Should().BeNull();
        result.Value.Versions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ModelNameInOtherCaseWithSpaces_When_Handling_Then_ReturnsThatModel()
    {
        var versions = new FakeModelVersionRepository();
        var spam = BuiltIn(MlModel.Spam, 1);
        versions.Add(spam);
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        var result = await handler.HandleAsync(new GetModelVersionsQuery("  sPaM "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Model.Should().Be(MlModel.Spam);
        result.Value.Versions.Select(v => v.Id).Should().Equal(spam.Id);
    }

    [Fact]
    public async Task Given_VersionsSeededOutOfOrder_When_Handling_Then_ReturnsOnlyThatModelNewestFirst()
    {
        var versions = new FakeModelVersionRepository();
        var v1 = BuiltIn(MlModel.Category, 1);
        var v3 = Accepted(MlModel.Category, 3);
        var v2 = Accepted(MlModel.Category, 2);
        versions.Add(v1);
        versions.Add(v3);
        versions.Add(BuiltIn(MlModel.Spam, 4));
        versions.Add(v2);
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Category"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Versions.Select(v => v.Version).Should().Equal(3, 2, 1);
        result.Value.Versions.Select(v => v.Id).Should().Equal(v3.Id, v2.Id, v1.Id);
    }

    [Fact]
    public async Task Given_ActiveVersionAndAnotherLoadedVersion_When_Handling_Then_ReturnsBothIds()
    {
        var versions = new FakeModelVersionRepository();
        var v1 = BuiltIn(MlModel.Category, 1);
        var v2 = Accepted(MlModel.Category, 2);
        v2.Activate(AdminId, Now);
        versions.Add(v1);
        versions.Add(v2);
        var activeModels = new FakeActiveModels();
        activeModels.Loaded[MlModel.Category] = v1.Id;
        var handler = new GetModelVersionsHandler(versions, activeModels);

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Category"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveVersionId.Should().Be(v2.Id);
        result.Value.LoadedVersionId.Should().Be(v1.Id);
        result.Value.Versions.Select(v => v.IsActive).Should().Equal(true, false);
    }

    [Fact]
    public async Task Given_NoActiveVersionButALoadedOne_When_Handling_Then_ActiveIsNullAndLoadedIsSet()
    {
        var versions = new FakeModelVersionRepository();
        var v1 = BuiltIn(MlModel.Spam, 1);
        versions.Add(v1);
        var activeModels = new FakeActiveModels();
        activeModels.Loaded[MlModel.Spam] = v1.Id;
        var handler = new GetModelVersionsHandler(versions, activeModels);

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Spam"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ActiveVersionId.Should().BeNull();
        result.Value.LoadedVersionId.Should().Be(v1.Id);
    }

    [Fact]
    public async Task Given_ActiveAcceptedVersion_When_Handling_Then_ItemHasEveryField()
    {
        var versions = new FakeModelVersionRepository();
        var version = Accepted(MlModel.Category, 2);
        version.Activate(AdminId, Now.AddDays(3));
        versions.Add(version);
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Category"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Versions.Should().ContainSingle().Subject;
        item.Id.Should().Be(version.Id);
        item.Version.Should().Be(2);
        item.Status.Should().Be(ModelVersionStatus.Accepted);
        item.IsActive.Should().BeTrue();
        item.Available.Should().BeTrue();
        item.RunId.Should().Be(RunId);
        item.CreatedAt.Should().Be(Now.AddDays(2));
        item.CreatedBy.Should().Be(AdminId);
        item.Algorithm.Should().Be("SdcaMaximumEntropy");
        item.Settings.Should().Be(new ModelSettings(MinConfidence: 0.55));
        item.Metrics.Should().NotBeNull();
        item.Metrics!.Value.GetProperty("f1").GetDouble().Should().Be(0.91);
        item.GateReasons.Should().BeEmpty();
        item.TrainRowCount.Should().Be(1200);
        item.FeedbackRowCount.Should().Be(35);
        item.DatasetSha256.Should().Be(DatasetSha);
        item.ModelSha256.Should().Be(ModelSha);
        item.ActivatedAt.Should().Be(Now.AddDays(3));
        item.ActivatedBy.Should().Be(AdminId);
    }

    [Fact]
    public async Task Given_BuiltInVersionWhoseFileIsNoLongerShipped_When_Handling_Then_ItIsNotAvailable()
    {
        var versions = new FakeModelVersionRepository();
        var stale = BuiltIn(MlModel.Category, 1);
        var current = BuiltIn(MlModel.Category, 2);
        versions.Add(stale);
        versions.Add(current);
        var activeModels = new FakeActiveModels();
        activeModels.UnavailableIds.Add(stale.Id);
        var handler = new GetModelVersionsHandler(versions, activeModels);

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Category"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Versions.Select(v => (v.Id, v.Available)).Should().Equal((current.Id, true), (stale.Id, false));
    }

    [Fact]
    public async Task Given_BuiltInVersion_When_Handling_Then_ItemHasNoMetricsNoRunAndNoCreator()
    {
        var versions = new FakeModelVersionRepository();
        versions.Add(BuiltIn(MlModel.Spam, 1));
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Spam"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Versions.Should().ContainSingle().Subject;
        item.Status.Should().Be(ModelVersionStatus.BuiltIn);
        item.Metrics.Should().BeNull();
        item.RunId.Should().BeNull();
        item.CreatedBy.Should().BeNull();
        item.Settings.Should().Be(ModelSettings.None);
        item.ActivatedAt.Should().BeNull();
        item.ActivatedBy.Should().BeNull();
    }

    [Fact]
    public async Task Given_RejectedVersion_When_Handling_Then_ItemHasTheGateReasons()
    {
        var versions = new FakeModelVersionRepository();
        versions.Add(ModelVersion.CreateTrained(Trained(MlModel.Spam, 2), TwoReasons).Value);
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Spam"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Versions.Should().ContainSingle().Subject;
        item.Status.Should().Be(ModelVersionStatus.Rejected);
        item.GateReasons.Should().Equal("F1 too low", "Recall too low");
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("   ")]
    public async Task Given_MetricsThatAreNotJson_When_Handling_Then_MetricsIsNull(string metrics)
    {
        var versions = new FakeModelVersionRepository();
        versions.Add(Accepted(MlModel.Spam, 2, metrics));
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        var result = await handler.HandleAsync(new GetModelVersionsQuery("Spam"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Versions.Should().ContainSingle().Which.Metrics.Should().BeNull();
    }

    [Fact]
    public async Task Given_Versions_When_Handling_Then_RepositoryAndVersionsAreUnchanged()
    {
        var versions = new FakeModelVersionRepository();
        var version = BuiltIn(MlModel.Category, 1);
        versions.Add(version);
        var handler = new GetModelVersionsHandler(versions, new FakeActiveModels());

        await handler.HandleAsync(new GetModelVersionsQuery("Category"), CancellationToken.None);

        versions.Items.Should().Equal(version);
        version.IsActive.Should().BeFalse();
    }
}
