using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.ModelVersions;

// One version of an ML model (Category or Spam). Version is a number unique per model; at most one version
// per model is active (IsActive, enforced by a partial unique index). The model bytes are not here: an
// Accepted version has its .zip in ModelArtifacts, a BuiltIn version is the file shipped in ml-models
// (identified by ModelSha256), a Rejected version has no file at all.
// Activation is always manual (an Admin), except the BuiltIn versions registered at startup.
public sealed class ModelVersion
{
    public const int MaxAlgorithmLength = 100;
    public const int Sha256Length = 64;
    public const int MaxGateReasonsLength = 4000;
    public const string BuiltInAlgorithm = "built-in";

    public Guid Id { get; private set; }
    public MlModel Model { get; private set; }
    public int Version { get; private set; }
    public ModelVersionStatus Status { get; private set; }
    public bool IsActive { get; private set; }
    // The retraining run that produced it; null for BuiltIn.
    public Guid? RunId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    // The Admin who asked for the retraining; null for BuiltIn.
    public Guid? CreatedBy { get; private set; }
    // Stryker disable once String : the factories always set Algorithm, so the default value is never observable
    public string Algorithm { get; private set; } = string.Empty;
    public ModelSettings Settings { get; private set; } = ModelSettings.None;
    // JSON with the metrics of this version and of the version that was active when it was evaluated; null for BuiltIn.
    public string? Metrics { get; private set; }
    // Why the quality gate rejected it, one reason per line; null when nothing failed.
    public string? GateReasons { get; private set; }
    public int? TrainRowCount { get; private set; }
    public int? FeedbackRowCount { get; private set; }
    public string? DatasetSha256 { get; private set; }
    // Stryker disable once String : the factories always set ModelSha256, so the default value is never observable
    public string ModelSha256 { get; private set; } = string.Empty;
    // The last activation; kept after a later deactivation.
    public DateTimeOffset? ActivatedAt { get; private set; }
    // Null when the system activated it (a BuiltIn version at startup).
    public Guid? ActivatedBy { get; private set; }

    private ModelVersion() { }

    /// <summary>
    /// The model file shipped with the API, registered at startup. Not active yet: the caller activates it.
    /// </summary>
    public static Result<ModelVersion> CreateBuiltIn(MlModel model, int version, string modelSha256, DateTimeOffset createdAt)
    {
        var error = ValidateCommon(model, version, modelSha256);
        if (error is not null)
            return Result<ModelVersion>.Failure(error);

        return new ModelVersion
        {
            Id = Guid.NewGuid(),
            Model = model,
            Version = version,
            Status = ModelVersionStatus.BuiltIn,
            CreatedAt = createdAt.ToUniversalTime(),
            Algorithm = BuiltInAlgorithm,
            ModelSha256 = NormalizeSha(modelSha256)
        };
    }

    /// <summary>
    /// A retrained model: Accepted when <paramref name="gateReasons"/> is empty, otherwise Rejected
    /// (the reasons are kept, one per line). Never active on creation: activation is manual.
    /// </summary>
    public static Result<ModelVersion> CreateTrained(TrainedModel trained, IReadOnlyCollection<string> gateReasons)
    {
        var error = ValidateCommon(trained.Model, trained.Version, trained.ModelSha256) ?? ValidateTrained(trained);
        if (error is not null)
            return Result<ModelVersion>.Failure(error);

        var reasons = gateReasons
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .ToList();
        var joined = reasons.Count == 0 ? null : string.Join('\n', reasons);
        // Stryker disable once Equality : at exactly MaxGateReasonsLength, joined[..MaxGateReasonsLength] is the same string
        if (joined is not null && joined.Length > MaxGateReasonsLength)
            joined = joined[..MaxGateReasonsLength];

        return new ModelVersion
        {
            Id = Guid.NewGuid(),
            Model = trained.Model,
            Version = trained.Version,
            Status = reasons.Count == 0 ? ModelVersionStatus.Accepted : ModelVersionStatus.Rejected,
            RunId = trained.RunId,
            CreatedAt = trained.CreatedAt.ToUniversalTime(),
            CreatedBy = trained.CreatedBy,
            Algorithm = trained.Algorithm.Trim(),
            Settings = trained.Settings,
            Metrics = trained.Metrics,
            GateReasons = joined,
            TrainRowCount = trained.TrainRowCount,
            FeedbackRowCount = trained.FeedbackRowCount,
            DatasetSha256 = NormalizeSha(trained.DatasetSha256),
            ModelSha256 = NormalizeSha(trained.ModelSha256)
        };
    }

    /// <summary>
    /// Makes this version the active one. The caller deactivates the previous active version of the same model
    /// (and saves that first, because of the unique index). <paramref name="activatedBy"/> is null for the system.
    /// </summary>
    public Result<ModelVersion> Activate(Guid? activatedBy, DateTimeOffset activatedAt)
    {
        var error = CheckCanActivate();
        if (error is not null)
            return Result<ModelVersion>.Failure(error);
        if (activatedBy == Guid.Empty)
            return Result<ModelVersion>.Failure(Error.Validation(
                "ModelVersion.ActivatedByEmpty", "Activated by must not be empty."));

        IsActive = true;
        ActivatedAt = activatedAt.ToUniversalTime();
        ActivatedBy = activatedBy;
        return this;
    }

    /// <summary>
    /// Why this version cannot be activated (Rejected, or already active); null when it can. Lets a caller
    /// check before changing anything else (the previous active version is deactivated and saved first).
    /// </summary>
    public Error? CheckCanActivate()
    {
        if (Status == ModelVersionStatus.Rejected)
            return Error.Validation("ModelVersion.Rejected", "A version rejected by the quality gate cannot be activated.");
        if (IsActive)
            return Error.Conflict("ModelVersion.AlreadyActive", "This version is already the active one.");
        return null;
    }

    // ActivatedAt and ActivatedBy stay: they describe the last activation.
    public void Deactivate() => IsActive = false;

    /// <summary>The reasons of a Rejected version, one per item; empty when there are none.</summary>
    public IReadOnlyList<string> GateReasonList() =>
        GateReasons is null ? [] : GateReasons.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public static bool IsSha256(string? value) =>
        value is not null
        && value.Trim().Length == Sha256Length
        && value.Trim().All(Uri.IsHexDigit);

    private static Error? ValidateCommon(MlModel model, int version, string? modelSha256)
    {
        if (!Enum.IsDefined(model))
            return Error.Validation("ModelVersion.ModelInvalid", "The model is not valid.");
        if (version < 0)
            return Error.Validation("ModelVersion.VersionInvalid", "The version number must not be negative.");
        if (!IsSha256(modelSha256))
            return Error.Validation("ModelVersion.ModelShaInvalid", "The model SHA-256 must have 64 hex characters.");
        return null;
    }

    private static Error? ValidateTrained(TrainedModel trained)
    {
        if (trained.RunId == Guid.Empty)
            return Error.Validation("ModelVersion.RunEmpty", "The run id must not be empty.");
        if (trained.CreatedBy == Guid.Empty)
            return Error.Validation("ModelVersion.CreatedByEmpty", "Created by must not be empty.");
        if (string.IsNullOrWhiteSpace(trained.Algorithm) || trained.Algorithm.Trim().Length > MaxAlgorithmLength)
            return Error.Validation("ModelVersion.AlgorithmInvalid",
                $"The algorithm must have between 1 and {MaxAlgorithmLength} characters.");
        if (!trained.Settings.IsValid)
            return Error.Validation("ModelVersion.SettingsInvalid", "The thresholds must be between 0 and 1.");
        if (trained.TrainRowCount < 0 || trained.FeedbackRowCount < 0)
            return Error.Validation("ModelVersion.RowCountInvalid", "The row counts must not be negative.");
        if (!IsSha256(trained.DatasetSha256))
            return Error.Validation("ModelVersion.DatasetShaInvalid", "The dataset SHA-256 must have 64 hex characters.");
        return null;
    }

    private static string NormalizeSha(string sha) => sha.Trim().ToLowerInvariant();
}

// What a retraining run produced for one model; Metrics is JSON (this version and the one active at the time).
public sealed record TrainedModel(
    MlModel Model,
    int Version,
    Guid RunId,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    string Algorithm,
    ModelSettings Settings,
    string? Metrics,
    int TrainRowCount,
    int FeedbackRowCount,
    string DatasetSha256,
    string ModelSha256);
