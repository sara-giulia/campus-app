using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.ModelVersions.ActivateModelVersion;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Admin.ModelVersions.ActivateModelVersion;

public class ActivateModelVersionHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RestoredAt = Now.AddMinutes(1);
    private static readonly Guid RunId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly string ModelSha = new('a', 64);
    private static readonly string[] NoReasons = [];
    private static readonly string[] OneReason = ["F1 too low"];

    private sealed record Setup(
        FakeModelVersionRepository Versions,
        FakeAuditLogRepository AuditLog,
        FakeActiveModels ActiveModels,
        FakeUnitOfWork UnitOfWork,
        MovableTimeProvider Clock,
        ActivateModelVersionHandler Handler);

    private static Setup Build(params ModelVersion[] seeded)
    {
        var versions = new FakeModelVersionRepository();
        versions.Items.AddRange(seeded);
        var auditLog = new FakeAuditLogRepository();
        var activeModels = new FakeActiveModels();
        var unitOfWork = new FakeUnitOfWork();
        var clock = new MovableTimeProvider(Now);
        var handler = new ActivateModelVersionHandler(versions, auditLog, activeModels, unitOfWork, clock);
        return new Setup(versions, auditLog, activeModels, unitOfWork, clock, handler);
    }

    private static TrainedModel Trained(MlModel model, int version) => new(
        model, version, RunId, AdminId, Now.AddDays(-1), "SdcaMaximumEntropy", ModelSettings.None, null, 100, 5,
        new string('b', 64), ModelSha);

    private static ModelVersion BuiltIn(int version, MlModel model = MlModel.Category) =>
        ModelVersion.CreateBuiltIn(model, version, ModelSha, Now.AddDays(-2)).Value;

    private static ModelVersion Accepted(int version, MlModel model = MlModel.Category) =>
        ModelVersion.CreateTrained(Trained(model, version), NoReasons).Value;

    private static ModelVersion ActiveBuiltIn(int version)
    {
        var builtIn = BuiltIn(version);
        builtIn.Activate(null, Now.AddDays(-2));
        return builtIn;
    }

    private static ActivateModelVersionCommand Command(ModelVersion version, string model = "Category") =>
        new(model, version.Id, AdminId);

    [Fact]
    public async Task Given_AcceptedVersionAndActiveBuiltIn_When_Handling_Then_ReturnsIdAndMovesTheActiveVersion()
    {
        var previous = ActiveBuiltIn(1);
        var version = Accepted(2);
        var setup = Build(previous, version);

        var result = await setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(version.Id);
        version.IsActive.Should().BeTrue();
        version.ActivatedAt.Should().Be(Now);
        version.ActivatedBy.Should().Be(AdminId);
        previous.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Given_PreviousActiveVersion_When_Handling_Then_CommitsTwiceInOneTransaction()
    {
        var previous = ActiveBuiltIn(1);
        var version = Accepted(2);
        var setup = Build(previous, version);

        await setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        setup.UnitOfWork.SaveCount.Should().Be(2);
        setup.UnitOfWork.TransactionCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_PreviousActiveVersion_When_Handling_Then_RecordsOneAuditEntryFromPreviousToNew()
    {
        var previous = ActiveBuiltIn(1);
        var version = Accepted(2);
        var setup = Build(previous, version);

        await setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        var entry = setup.AuditLog.Items.Should().ContainSingle().Subject;
        entry.OccurredAt.Should().Be(Now);
        entry.ActorId.Should().Be(AdminId);
        entry.ActorRole.Should().Be(AuditActorRole.Admin);
        entry.Action.Should().Be(AuditAction.ModelVersionActivated);
        entry.TargetType.Should().Be(AuditTargetType.ModelVersion);
        entry.TargetId.Should().Be(version.Id.ToString());
        entry.Details.Should().Be("v1 -> v2");
    }

    [Fact]
    public async Task Given_PreviousActiveVersion_When_Handling_Then_LoadsTheNewModelIntoTheRegistry()
    {
        var previous = ActiveBuiltIn(1);
        var version = Accepted(2);
        var setup = Build(previous, version);
        setup.ActiveModels.Loaded[MlModel.Category] = previous.Id;

        await setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        setup.ActiveModels.LoadedVersions.Should().Equal(version);
        setup.ActiveModels.ActiveVersionId(MlModel.Category).Should().Be(version.Id);
    }

    [Fact]
    public async Task Given_PreviousActiveVersion_When_Handling_Then_RegistryIsSwappedOnlyAfterTheCommit()
    {
        var previous = ActiveBuiltIn(1);
        var version = Accepted(2);
        var setup = Build(previous, version);
        setup.ActiveModels.Loaded[MlModel.Category] = previous.Id;
        var stateAtLoad = (SaveCount: -1, NewActive: false, PreviousActive: true, Audits: -1, Loaded: (Guid?)null);
        setup.ActiveModels.OnLoad = _ => stateAtLoad = (setup.UnitOfWork.SaveCount, version.IsActive, previous.IsActive,
            setup.AuditLog.Items.Count, setup.ActiveModels.ActiveVersionId(MlModel.Category));

        await setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        stateAtLoad.Should().Be((2, true, false, 1, (Guid?)previous.Id));
    }

    [Fact]
    public async Task Given_NoActiveVersion_When_Handling_Then_ActivatesWithOneCommitAndNoneInTheAuditEntry()
    {
        var version = BuiltIn(1);
        var setup = Build(version);

        var result = await setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        version.IsActive.Should().BeTrue();
        setup.UnitOfWork.SaveCount.Should().Be(1);
        setup.UnitOfWork.TransactionCount.Should().Be(1);
        setup.AuditLog.Items.Should().ContainSingle().Which.Details.Should().Be("none -> v1");
        setup.ActiveModels.LoadedVersions.Should().Equal(version);
    }

    [Fact]
    public async Task Given_OlderVersion_When_RollingBack_Then_OlderVersionIsActiveAndAuditSaysV3ToV1()
    {
        var older = BuiltIn(1);
        var current = Accepted(3);
        current.Activate(AdminId, Now.AddDays(-1));
        var setup = Build(older, current);

        var result = await setup.Handler.HandleAsync(Command(older), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        older.IsActive.Should().BeTrue();
        current.IsActive.Should().BeFalse();
        setup.AuditLog.Items.Should().ContainSingle().Which.Details.Should().Be("v3 -> v1");
    }

    [Fact]
    public async Task Given_ActiveVersionOfTheOtherModel_When_Handling_Then_ItStaysActive()
    {
        var spam = BuiltIn(1, MlModel.Spam);
        spam.Activate(null, Now.AddDays(-2));
        var version = Accepted(2);
        var setup = Build(spam, version);

        var result = await setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        spam.IsActive.Should().BeTrue();
        setup.AuditLog.Items.Should().ContainSingle().Which.Details.Should().Be("none -> v2");
    }

    [Fact]
    public async Task Given_ModelNameInOtherCaseWithSpaces_When_Handling_Then_ReturnsSuccess()
    {
        var version = Accepted(2, MlModel.Spam);
        var setup = Build(version);

        var result = await setup.Handler.HandleAsync(Command(version, "  sPAM "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        version.IsActive.Should().BeTrue();
    }

    [Theory]
    [InlineData("Price")]
    [InlineData("0")]
    [InlineData("")]
    public async Task Given_UnknownModel_When_Handling_Then_ReturnsNotFoundWithoutLookingUpTheVersion(string model)
    {
        var version = Accepted(2);
        var setup = Build(version);

        var result = await setup.Handler.HandleAsync(Command(version, model), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.NotFound", $"Model version '{version.Id}' was not found.", ErrorType.NotFound));
        setup.Versions.GetByIdCount.Should().Be(0);
        version.IsActive.Should().BeFalse();
        setup.UnitOfWork.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownVersionId_When_Handling_Then_ReturnsNotFoundAndChangesNothing()
    {
        var previous = ActiveBuiltIn(1);
        var setup = Build(previous);
        var unknownId = new Guid("99999999-9999-9999-9999-999999999999");

        var result = await setup.Handler.HandleAsync(
            new ActivateModelVersionCommand("Category", unknownId, AdminId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.NotFound", $"Model version '{unknownId}' was not found.", ErrorType.NotFound));
        previous.IsActive.Should().BeTrue();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.UnitOfWork.TransactionCount.Should().Be(0);
        setup.AuditLog.Items.Should().BeEmpty();
        setup.ActiveModels.LoadedVersions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_VersionOfTheOtherModel_When_Handling_Then_ReturnsNotFoundAndChangesNothing()
    {
        var spamVersion = Accepted(2, MlModel.Spam);
        var setup = Build(spamVersion);

        var result = await setup.Handler.HandleAsync(Command(spamVersion, "Category"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.NotFound", $"Model version '{spamVersion.Id}' was not found.", ErrorType.NotFound));
        spamVersion.IsActive.Should().BeFalse();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.AuditLog.Items.Should().BeEmpty();
        setup.ActiveModels.LoadedVersions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RejectedVersion_When_Handling_Then_ReturnsRejectedAndChangesNothing()
    {
        var previous = ActiveBuiltIn(1);
        var rejected = ModelVersion.CreateTrained(Trained(MlModel.Category, 2), OneReason).Value;
        var setup = Build(previous, rejected);

        var result = await setup.Handler.HandleAsync(Command(rejected), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.Rejected", "A version rejected by the quality gate cannot be activated.", ErrorType.Validation));
        rejected.IsActive.Should().BeFalse();
        previous.IsActive.Should().BeTrue();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.AuditLog.Items.Should().BeEmpty();
        setup.ActiveModels.LoadedVersions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_RejectedVersionThatIsAlsoUnavailable_When_Handling_Then_ReturnsRejectedFirst()
    {
        var rejected = ModelVersion.CreateTrained(Trained(MlModel.Category, 2), OneReason).Value;
        var setup = Build(rejected);
        setup.ActiveModels.UnavailableIds.Add(rejected.Id);

        var result = await setup.Handler.HandleAsync(Command(rejected), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.Rejected");
        setup.ActiveModels.IsAvailableCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ActiveVersion_When_Handling_Then_ReturnsAlreadyActiveAndChangesNothing()
    {
        var active = ActiveBuiltIn(1);
        var setup = Build(active);

        var result = await setup.Handler.HandleAsync(Command(active), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.AlreadyActive", "This version is already the active one.", ErrorType.Conflict));
        active.IsActive.Should().BeTrue();
        active.ActivatedBy.Should().BeNull();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.AuditLog.Items.Should().BeEmpty();
        setup.ActiveModels.LoadedVersions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_BuiltInVersionNoLongerShipped_When_Handling_Then_ReturnsUnavailableWithoutCommitOrAudit()
    {
        var previous = Accepted(3);
        previous.Activate(AdminId, Now.AddDays(-1));
        var stale = BuiltIn(1);
        var setup = Build(stale, previous);
        setup.ActiveModels.UnavailableIds.Add(stale.Id);

        var result = await setup.Handler.HandleAsync(Command(stale), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.Unavailable",
            "v1 is a built-in model that is no longer shipped with the API, so it cannot be activated.",
            ErrorType.Validation));
        stale.IsActive.Should().BeFalse();
        previous.IsActive.Should().BeTrue();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.UnitOfWork.TransactionCount.Should().Be(0);
        setup.AuditLog.Items.Should().BeEmpty();
        setup.ActiveModels.LoadedVersions.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ModelThatCannotBeLoaded_When_Handling_Then_ExceptionGoesOnAndPreviousIsActiveAgain()
    {
        var previous = ActiveBuiltIn(1);
        var version = Accepted(2);
        var setup = Build(previous, version);
        setup.ActiveModels.LoadException = new InvalidOperationException("The model file is corrupt.");
        setup.ActiveModels.OnLoad = _ => setup.Clock.Now = RestoredAt;

        var act = () => setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The model file is corrupt.");
        previous.IsActive.Should().BeTrue();
        previous.ActivatedAt.Should().Be(RestoredAt);
        previous.ActivatedBy.Should().Be(AdminId);
        version.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Given_ModelThatCannotBeLoaded_When_Handling_Then_RecordsTheActivationAndTheRestore()
    {
        var previous = ActiveBuiltIn(1);
        var version = Accepted(2);
        var setup = Build(previous, version);
        setup.ActiveModels.LoadException = new InvalidOperationException("The model file is corrupt.");
        setup.ActiveModels.OnLoad = _ => setup.Clock.Now = RestoredAt;

        var act = () => setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        setup.AuditLog.Items.Select(e => (e.OccurredAt, e.TargetId, e.Details)).Should().Equal(
            (Now, version.Id.ToString(), "v1 -> v2"),
            (RestoredAt, previous.Id.ToString(), "v2 -> v1 (restored: v2 could not be loaded)"));
        setup.AuditLog.Items.Should().OnlyContain(e =>
            e.ActorId == AdminId && e.ActorRole == AuditActorRole.Admin && e.Action == AuditAction.ModelVersionActivated);
    }

    [Fact]
    public async Task Given_ModelThatCannotBeLoaded_When_Handling_Then_RestoreIsCommittedAndRegistryKeepsPrevious()
    {
        var previous = ActiveBuiltIn(1);
        var version = Accepted(2);
        var setup = Build(previous, version);
        setup.ActiveModels.Loaded[MlModel.Category] = previous.Id;
        setup.ActiveModels.LoadException = new InvalidOperationException("The model file is corrupt.");

        var act = () => setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        setup.UnitOfWork.SaveCount.Should().Be(4);
        setup.UnitOfWork.TransactionCount.Should().Be(2);
        setup.ActiveModels.LoadedVersions.Should().Equal(version);
        setup.ActiveModels.ActiveVersionId(MlModel.Category).Should().Be(previous.Id);
    }

    [Fact]
    public async Task Given_NoPreviousAndModelThatCannotBeLoaded_When_Handling_Then_VersionIsDeactivatedAndExceptionGoesOn()
    {
        var version = Accepted(2);
        var setup = Build(version);
        setup.ActiveModels.LoadException = new InvalidOperationException("The model file is corrupt.");

        var act = () => setup.Handler.HandleAsync(Command(version), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The model file is corrupt.");
        version.IsActive.Should().BeFalse();
        setup.UnitOfWork.SaveCount.Should().Be(2);
        setup.UnitOfWork.TransactionCount.Should().Be(1);
        setup.AuditLog.Items.Should().ContainSingle().Which.Details.Should().Be("none -> v2");
        setup.ActiveModels.ActiveVersionId(MlModel.Category).Should().BeNull();
    }

    [Fact]
    public async Task Given_EmptyAdminId_When_Handling_Then_ThrowsBeforeTheAuditEntryAndTheLoad()
    {
        var version = Accepted(2);
        var setup = Build(version);

        var act = () => setup.Handler.HandleAsync(
            new ActivateModelVersionCommand("Category", version.Id, Guid.Empty), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Activated by must not be empty.");
        version.IsActive.Should().BeFalse();
        setup.UnitOfWork.SaveCount.Should().Be(0);
        setup.AuditLog.Items.Should().BeEmpty();
        setup.ActiveModels.LoadedVersions.Should().BeEmpty();
    }
}
