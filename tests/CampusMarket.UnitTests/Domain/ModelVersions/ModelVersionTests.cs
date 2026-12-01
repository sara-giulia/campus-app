using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Domain.ModelVersions;

public class ModelVersionTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid RunId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OtherAdminId = new("33333333-3333-3333-3333-333333333333");
    private static readonly string ModelSha = new('a', 64);
    private static readonly string DatasetSha = new('b', 64);
    private static readonly string[] NoReasons = [];
    private static readonly string[] OneReason = ["Macro F1 is lower than the active version"];
    private static readonly string[] ReasonsWithBlanks = ["  F1 too low  ", "", "   ", "Recall too low"];
    private static readonly string[] OnlyBlankReasons = ["", "   "];

    private static TrainedModel Trained() => new(
        MlModel.Spam, 3, RunId, AdminId, Now, "SdcaLogisticRegression", new ModelSettings(Threshold: 0.42),
        "{\"f1\":0.91}", 1200, 35, DatasetSha, ModelSha);

    private static ModelVersion BuiltIn() => ModelVersion.CreateBuiltIn(MlModel.Category, 1, ModelSha, Now).Value;

    private static ModelVersion Accepted() => ModelVersion.CreateTrained(Trained(), NoReasons).Value;

    private static ModelVersion Rejected() => ModelVersion.CreateTrained(Trained(), OneReason).Value;

    [Fact]
    public void Given_ValidData_When_CreatingBuiltIn_Then_ReturnsInactiveBuiltInVersionWithEveryField()
    {
        var result = ModelVersion.CreateBuiltIn(MlModel.Category, 1, ModelSha, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.Model.Should().Be(MlModel.Category);
        result.Value.Version.Should().Be(1);
        result.Value.Status.Should().Be(ModelVersionStatus.BuiltIn);
        result.Value.IsActive.Should().BeFalse();
        result.Value.RunId.Should().BeNull();
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.CreatedBy.Should().BeNull();
        result.Value.Algorithm.Should().Be(ModelVersion.BuiltInAlgorithm);
        result.Value.Algorithm.Should().Be("built-in");
        result.Value.Settings.Should().Be(ModelSettings.None);
        result.Value.Metrics.Should().BeNull();
        result.Value.GateReasons.Should().BeNull();
        result.Value.TrainRowCount.Should().BeNull();
        result.Value.FeedbackRowCount.Should().BeNull();
        result.Value.DatasetSha256.Should().BeNull();
        result.Value.ModelSha256.Should().Be(ModelSha);
        result.Value.ActivatedAt.Should().BeNull();
        result.Value.ActivatedBy.Should().BeNull();
    }

    [Fact]
    public void Given_CreatedAtWithOffset_When_CreatingBuiltIn_Then_CreatedAtIsStoredInUtc()
    {
        var createdAt = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(2));

        var result = ModelVersion.CreateBuiltIn(MlModel.Spam, 1, ModelSha, createdAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.CreatedAt.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Given_UpperCaseShaWithSpaces_When_CreatingBuiltIn_Then_ShaIsTrimmedAndLowerCase()
    {
        var sha = "  " + new string('A', 64) + "  ";

        var result = ModelVersion.CreateBuiltIn(MlModel.Spam, 1, sha, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.ModelSha256.Should().Be(new string('a', 64));
    }

    [Fact]
    public void Given_VersionZero_When_CreatingBuiltIn_Then_ReturnsSuccess()
    {
        var result = ModelVersion.CreateBuiltIn(MlModel.Spam, 0, ModelSha, Now);

        result.IsSuccess.Should().BeTrue();
        result.Value.Version.Should().Be(0);
    }

    [Fact]
    public void Given_UndefinedModel_When_CreatingBuiltIn_Then_ReturnsModelInvalid()
    {
        var result = ModelVersion.CreateBuiltIn((MlModel)99, 1, ModelSha, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("ModelVersion.ModelInvalid", "The model is not valid.", ErrorType.Validation));
    }

    [Fact]
    public void Given_NegativeVersion_When_CreatingBuiltIn_Then_ReturnsVersionInvalid()
    {
        var result = ModelVersion.CreateBuiltIn(MlModel.Spam, -1, ModelSha, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.VersionInvalid", "The version number must not be negative.", ErrorType.Validation));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(63)]
    [InlineData(65)]
    public void Given_ShaOfWrongLength_When_CreatingBuiltIn_Then_ReturnsModelShaInvalid(int length)
    {
        var result = ModelVersion.CreateBuiltIn(MlModel.Spam, 1, new string('a', length), Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.ModelShaInvalid", "The model SHA-256 must have 64 hex characters.", ErrorType.Validation));
    }

    [Fact]
    public void Given_ShaWithNonHexCharacter_When_CreatingBuiltIn_Then_ReturnsModelShaInvalid()
    {
        var result = ModelVersion.CreateBuiltIn(MlModel.Spam, 1, new string('a', 63) + "g", Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.ModelShaInvalid");
    }

    [Fact]
    public void Given_UndefinedModelAndNegativeVersion_When_CreatingBuiltIn_Then_ReturnsModelInvalidFirst()
    {
        var result = ModelVersion.CreateBuiltIn((MlModel)99, -1, "bad", Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.ModelInvalid");
    }

    [Fact]
    public void Given_NegativeVersionAndBadSha_When_CreatingBuiltIn_Then_ReturnsVersionInvalidFirst()
    {
        var result = ModelVersion.CreateBuiltIn(MlModel.Spam, -1, "bad", Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.VersionInvalid");
    }

    [Fact]
    public void Given_NoGateReasons_When_CreatingTrained_Then_ReturnsInactiveAcceptedVersionWithEveryField()
    {
        var result = ModelVersion.CreateTrained(Trained(), NoReasons);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBe(Guid.Empty);
        result.Value.Model.Should().Be(MlModel.Spam);
        result.Value.Version.Should().Be(3);
        result.Value.Status.Should().Be(ModelVersionStatus.Accepted);
        result.Value.IsActive.Should().BeFalse();
        result.Value.RunId.Should().Be(RunId);
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.CreatedBy.Should().Be(AdminId);
        result.Value.Algorithm.Should().Be("SdcaLogisticRegression");
        result.Value.Settings.Should().Be(new ModelSettings(Threshold: 0.42));
        result.Value.Metrics.Should().Be("{\"f1\":0.91}");
        result.Value.GateReasons.Should().BeNull();
        result.Value.GateReasonList().Should().BeEmpty();
        result.Value.TrainRowCount.Should().Be(1200);
        result.Value.FeedbackRowCount.Should().Be(35);
        result.Value.DatasetSha256.Should().Be(DatasetSha);
        result.Value.ModelSha256.Should().Be(ModelSha);
        result.Value.ActivatedAt.Should().BeNull();
        result.Value.ActivatedBy.Should().BeNull();
    }

    [Fact]
    public void Given_TrainedTwice_When_Creating_Then_ReturnsTwoDifferentIds()
    {
        var first = ModelVersion.CreateTrained(Trained(), NoReasons);
        var second = ModelVersion.CreateTrained(Trained(), NoReasons);

        first.Value.Id.Should().NotBe(second.Value.Id);
    }

    [Fact]
    public void Given_GateReasons_When_CreatingTrained_Then_ReturnsRejectedWithTrimmedReasonsOnePerLine()
    {
        var result = ModelVersion.CreateTrained(Trained(), ReasonsWithBlanks);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ModelVersionStatus.Rejected);
        result.Value.GateReasons.Should().Be("F1 too low\nRecall too low");
        result.Value.GateReasonList().Should().Equal("F1 too low", "Recall too low");
    }

    [Fact]
    public void Given_OnlyBlankGateReasons_When_CreatingTrained_Then_ReturnsAcceptedWithoutReasons()
    {
        var result = ModelVersion.CreateTrained(Trained(), OnlyBlankReasons);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ModelVersionStatus.Accepted);
        result.Value.GateReasons.Should().BeNull();
    }

    [Fact]
    public void Given_GateReasonsLongerThanMax_When_CreatingTrained_Then_ReasonsAreCutToMax()
    {
        string[] reasons = [new string('r', ModelVersion.MaxGateReasonsLength), "second"];

        var result = ModelVersion.CreateTrained(Trained(), reasons);

        result.IsSuccess.Should().BeTrue();
        result.Value.GateReasons.Should().Be(new string('r', ModelVersion.MaxGateReasonsLength));
    }

    [Fact]
    public void Given_GateReasonsOfExactlyMaxLength_When_CreatingTrained_Then_ReasonsAreKept()
    {
        string[] reasons = [new string('r', ModelVersion.MaxGateReasonsLength - 2), "s"];

        var result = ModelVersion.CreateTrained(Trained(), reasons);

        result.IsSuccess.Should().BeTrue();
        result.Value.GateReasons.Should().Be(new string('r', ModelVersion.MaxGateReasonsLength - 2) + "\ns");
    }

    [Fact]
    public void Given_CreatedAtWithOffsetAndUpperCaseShas_When_CreatingTrained_Then_StoredInUtcAndLowerCase()
    {
        var trained = Trained() with
        {
            CreatedAt = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(2)),
            Algorithm = "  FastTree  ",
            DatasetSha256 = " " + new string('B', 64) + " ",
            ModelSha256 = new string('A', 64)
        };

        var result = ModelVersion.CreateTrained(trained, NoReasons);

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedAt.Should().Be(Now);
        result.Value.CreatedAt.Offset.Should().Be(TimeSpan.Zero);
        result.Value.Algorithm.Should().Be("FastTree");
        result.Value.DatasetSha256.Should().Be(DatasetSha);
        result.Value.ModelSha256.Should().Be(ModelSha);
    }

    [Fact]
    public void Given_UndefinedModelAndEmptyRun_When_CreatingTrained_Then_ReturnsModelInvalidFirst()
    {
        var trained = Trained() with { Model = (MlModel)99, RunId = Guid.Empty };

        var result = ModelVersion.CreateTrained(trained, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.ModelInvalid");
    }

    [Fact]
    public void Given_NegativeVersion_When_CreatingTrained_Then_ReturnsVersionInvalid()
    {
        var result = ModelVersion.CreateTrained(Trained() with { Version = -1 }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.VersionInvalid");
    }

    [Fact]
    public void Given_BadModelSha_When_CreatingTrained_Then_ReturnsModelShaInvalid()
    {
        var result = ModelVersion.CreateTrained(Trained() with { ModelSha256 = "abc" }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.ModelShaInvalid");
    }

    [Fact]
    public void Given_EmptyRunId_When_CreatingTrained_Then_ReturnsRunEmpty()
    {
        var result = ModelVersion.CreateTrained(Trained() with { RunId = Guid.Empty }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error("ModelVersion.RunEmpty", "The run id must not be empty.", ErrorType.Validation));
    }

    [Fact]
    public void Given_EmptyRunIdAndEmptyCreatedBy_When_CreatingTrained_Then_ReturnsRunEmptyFirst()
    {
        var result = ModelVersion.CreateTrained(Trained() with { RunId = Guid.Empty, CreatedBy = Guid.Empty }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.RunEmpty");
    }

    [Fact]
    public void Given_EmptyCreatedBy_When_CreatingTrained_Then_ReturnsCreatedByEmpty()
    {
        var result = ModelVersion.CreateTrained(Trained() with { CreatedBy = Guid.Empty }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.CreatedByEmpty", "Created by must not be empty.", ErrorType.Validation));
    }

    [Fact]
    public void Given_EmptyCreatedByAndBlankAlgorithm_When_CreatingTrained_Then_ReturnsCreatedByEmptyFirst()
    {
        var result = ModelVersion.CreateTrained(Trained() with { CreatedBy = Guid.Empty, Algorithm = "" }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.CreatedByEmpty");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_BlankAlgorithm_When_CreatingTrained_Then_ReturnsAlgorithmInvalid(string algorithm)
    {
        var result = ModelVersion.CreateTrained(Trained() with { Algorithm = algorithm }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.AlgorithmInvalid",
            $"The algorithm must have between 1 and {ModelVersion.MaxAlgorithmLength} characters.",
            ErrorType.Validation));
    }

    [Fact]
    public void Given_AlgorithmLongerThanMax_When_CreatingTrained_Then_ReturnsAlgorithmInvalid()
    {
        var algorithm = new string('a', ModelVersion.MaxAlgorithmLength + 1);

        var result = ModelVersion.CreateTrained(Trained() with { Algorithm = algorithm }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.AlgorithmInvalid");
    }

    [Fact]
    public void Given_AlgorithmOfMaxLengthWithSpaces_When_CreatingTrained_Then_ReturnsSuccess()
    {
        var algorithm = "  " + new string('a', ModelVersion.MaxAlgorithmLength) + "  ";

        var result = ModelVersion.CreateTrained(Trained() with { Algorithm = algorithm }, NoReasons);

        result.IsSuccess.Should().BeTrue();
        result.Value.Algorithm.Should().Be(new string('a', ModelVersion.MaxAlgorithmLength));
    }

    [Fact]
    public void Given_BlankAlgorithmAndInvalidSettings_When_CreatingTrained_Then_ReturnsAlgorithmInvalidFirst()
    {
        var trained = Trained() with { Algorithm = " ", Settings = new ModelSettings(Threshold: 2) };

        var result = ModelVersion.CreateTrained(trained, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.AlgorithmInvalid");
    }

    [Theory]
    [InlineData(1.1, null)]
    [InlineData(-0.1, null)]
    [InlineData(null, 1.5)]
    [InlineData(null, -0.01)]
    public void Given_ThresholdOutsideZeroToOne_When_CreatingTrained_Then_ReturnsSettingsInvalid(
        double? threshold, double? minConfidence)
    {
        var trained = Trained() with { Settings = new ModelSettings(threshold, minConfidence) };

        var result = ModelVersion.CreateTrained(trained, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.SettingsInvalid", "The thresholds must be between 0 and 1.", ErrorType.Validation));
    }

    [Theory]
    [InlineData(0.0, 1.0)]
    [InlineData(1.0, 0.0)]
    [InlineData(null, null)]
    public void Given_ThresholdsAtTheEdges_When_CreatingTrained_Then_StoresTheSettings(
        double? threshold, double? minConfidence)
    {
        var settings = new ModelSettings(threshold, minConfidence);

        var result = ModelVersion.CreateTrained(Trained() with { Settings = settings }, NoReasons);

        result.IsSuccess.Should().BeTrue();
        result.Value.Settings.Should().Be(settings);
    }

    [Fact]
    public void Given_InvalidSettingsAndNegativeRowCount_When_CreatingTrained_Then_ReturnsSettingsInvalidFirst()
    {
        var trained = Trained() with { Settings = new ModelSettings(MinConfidence: 2), TrainRowCount = -1 };

        var result = ModelVersion.CreateTrained(trained, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.SettingsInvalid");
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void Given_NegativeRowCount_When_CreatingTrained_Then_ReturnsRowCountInvalid(int train, int feedback)
    {
        var trained = Trained() with { TrainRowCount = train, FeedbackRowCount = feedback };

        var result = ModelVersion.CreateTrained(trained, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.RowCountInvalid", "The row counts must not be negative.", ErrorType.Validation));
    }

    [Fact]
    public void Given_ZeroRowCounts_When_CreatingTrained_Then_ReturnsSuccess()
    {
        var trained = Trained() with { TrainRowCount = 0, FeedbackRowCount = 0 };

        var result = ModelVersion.CreateTrained(trained, NoReasons);

        result.IsSuccess.Should().BeTrue();
        result.Value.TrainRowCount.Should().Be(0);
        result.Value.FeedbackRowCount.Should().Be(0);
    }

    [Fact]
    public void Given_NegativeRowCountAndBadDatasetSha_When_CreatingTrained_Then_ReturnsRowCountInvalidFirst()
    {
        var trained = Trained() with { FeedbackRowCount = -1, DatasetSha256 = "bad" };

        var result = ModelVersion.CreateTrained(trained, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.RowCountInvalid");
    }

    [Fact]
    public void Given_BadDatasetSha_When_CreatingTrained_Then_ReturnsDatasetShaInvalid()
    {
        var result = ModelVersion.CreateTrained(Trained() with { DatasetSha256 = new string('b', 63) }, NoReasons);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.DatasetShaInvalid", "The dataset SHA-256 must have 64 hex characters.", ErrorType.Validation));
    }

    [Fact]
    public void Given_BuiltInVersion_When_ActivatingByAdmin_Then_IsActiveWithActivationTimeAndAdmin()
    {
        var version = BuiltIn();
        var activatedAt = new DateTimeOffset(2026, 1, 1, 13, 0, 0, TimeSpan.FromHours(2));

        var result = version.Activate(AdminId, activatedAt);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(version);
        version.IsActive.Should().BeTrue();
        version.ActivatedAt.Should().Be(Now.AddHours(1));
        version.ActivatedAt!.Value.Offset.Should().Be(TimeSpan.Zero);
        version.ActivatedBy.Should().Be(AdminId);
    }

    [Fact]
    public void Given_BuiltInVersion_When_ActivatingBySystem_Then_ActivatedByIsNull()
    {
        var version = BuiltIn();

        var result = version.Activate(null, Now);

        result.IsSuccess.Should().BeTrue();
        version.IsActive.Should().BeTrue();
        version.ActivatedBy.Should().BeNull();
    }

    [Fact]
    public void Given_AcceptedVersion_When_Activating_Then_IsActive()
    {
        var version = Accepted();

        var result = version.Activate(AdminId, Now);

        result.IsSuccess.Should().BeTrue();
        version.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Given_RejectedVersion_When_Activating_Then_ReturnsRejectedAndChangesNothing()
    {
        var version = Rejected();

        var result = version.Activate(AdminId, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.Rejected", "A version rejected by the quality gate cannot be activated.", ErrorType.Validation));
        version.IsActive.Should().BeFalse();
        version.ActivatedAt.Should().BeNull();
        version.ActivatedBy.Should().BeNull();
    }

    [Fact]
    public void Given_ActiveVersion_When_ActivatingAgain_Then_ReturnsAlreadyActiveAndKeepsFirstActivation()
    {
        var version = BuiltIn();
        version.Activate(AdminId, Now);

        var result = version.Activate(OtherAdminId, Now.AddHours(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.AlreadyActive", "This version is already the active one.", ErrorType.Conflict));
        version.IsActive.Should().BeTrue();
        version.ActivatedAt.Should().Be(Now);
        version.ActivatedBy.Should().Be(AdminId);
    }

    [Fact]
    public void Given_EmptyAdminId_When_Activating_Then_ReturnsActivatedByEmptyAndChangesNothing()
    {
        var version = BuiltIn();

        var result = version.Activate(Guid.Empty, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(new Error(
            "ModelVersion.ActivatedByEmpty", "Activated by must not be empty.", ErrorType.Validation));
        version.IsActive.Should().BeFalse();
        version.ActivatedAt.Should().BeNull();
        version.ActivatedBy.Should().BeNull();
    }

    [Fact]
    public void Given_RejectedVersionAndEmptyAdminId_When_Activating_Then_ReturnsRejectedFirst()
    {
        var version = Rejected();

        var result = version.Activate(Guid.Empty, Now);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ModelVersion.Rejected");
    }

    [Fact]
    public void Given_InactiveBuiltInVersion_When_CheckingCanActivate_Then_ReturnsNull()
    {
        var version = BuiltIn();

        var error = version.CheckCanActivate();

        error.Should().BeNull();
    }

    [Fact]
    public void Given_InactiveAcceptedVersion_When_CheckingCanActivate_Then_ReturnsNull()
    {
        var version = Accepted();

        var error = version.CheckCanActivate();

        error.Should().BeNull();
    }

    [Fact]
    public void Given_RejectedVersion_When_CheckingCanActivate_Then_ReturnsRejected()
    {
        var version = Rejected();

        var error = version.CheckCanActivate();

        error.Should().Be(new Error(
            "ModelVersion.Rejected", "A version rejected by the quality gate cannot be activated.", ErrorType.Validation));
    }

    [Fact]
    public void Given_ActiveVersion_When_CheckingCanActivate_Then_ReturnsAlreadyActive()
    {
        var version = BuiltIn();
        version.Activate(AdminId, Now);

        var error = version.CheckCanActivate();

        error.Should().Be(new Error(
            "ModelVersion.AlreadyActive", "This version is already the active one.", ErrorType.Conflict));
    }

    [Fact]
    public void Given_ActiveVersion_When_Deactivating_Then_IsInactiveAndKeepsLastActivation()
    {
        var version = BuiltIn();
        version.Activate(AdminId, Now);

        version.Deactivate();

        version.IsActive.Should().BeFalse();
        version.ActivatedAt.Should().Be(Now);
        version.ActivatedBy.Should().Be(AdminId);
        version.CheckCanActivate().Should().BeNull();
    }

    [Fact]
    public void Given_DeactivatedVersion_When_ActivatingAgain_Then_ActivationIsReplaced()
    {
        var version = BuiltIn();
        version.Activate(AdminId, Now);
        version.Deactivate();

        var result = version.Activate(OtherAdminId, Now.AddHours(2));

        result.IsSuccess.Should().BeTrue();
        version.IsActive.Should().BeTrue();
        version.ActivatedAt.Should().Be(Now.AddHours(2));
        version.ActivatedBy.Should().Be(OtherAdminId);
    }

    [Fact]
    public void Given_VersionWithoutReasons_When_GettingGateReasonList_Then_ReturnsEmpty()
    {
        var version = BuiltIn();

        var reasons = version.GateReasonList();

        reasons.Should().BeEmpty();
    }

    [Fact]
    public void Given_RejectedVersion_When_GettingGateReasonList_Then_ReturnsTheReasons()
    {
        var version = Rejected();

        var reasons = version.GateReasonList();

        reasons.Should().Equal("Macro F1 is lower than the active version");
    }

    [Fact]
    public void Given_Null_When_CheckingIsSha256_Then_ReturnsFalse()
    {
        var isSha = ModelVersion.IsSha256(null);

        isSha.Should().BeFalse();
    }

    [Fact]
    public void Given_UpperCaseHexWithSpaces_When_CheckingIsSha256_Then_ReturnsTrue()
    {
        var isSha = ModelVersion.IsSha256(" " + new string('F', 32) + new string('0', 32) + " ");

        isSha.Should().BeTrue();
    }

    [Fact]
    public void Given_SixtyFourNonHexCharacters_When_CheckingIsSha256_Then_ReturnsFalse()
    {
        var isSha = ModelVersion.IsSha256(new string('z', 64));

        isSha.Should().BeFalse();
    }
}
