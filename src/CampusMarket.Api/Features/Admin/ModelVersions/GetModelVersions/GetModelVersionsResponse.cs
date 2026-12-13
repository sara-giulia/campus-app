using System.Text.Json;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Features.Admin.ModelVersions.GetModelVersions;

// Versions are newest first. ActiveVersionId is the version marked active in the database
// (null when the model has none yet); LoadedVersionId is the one the API predicts with right now.
// The two differ only for a moment during an activation, or when the startup load failed.
public sealed record GetModelVersionsResponse(
    MlModel Model,
    Guid? ActiveVersionId,
    Guid? LoadedVersionId,
    IReadOnlyList<ModelVersionItem> Versions);

// Settings has the thresholds of the version (null values: appsettings applies, as for BuiltIn).
// Metrics is the JSON the retraining saved (this version and the one active at that time); null for BuiltIn.
// Available is false only for a BuiltIn version whose model file is no longer shipped (it cannot be activated).
// GateReasons is empty unless the quality gate rejected the version. CreatedBy and ActivatedBy are member ids
// (null for the system): no names or emails leave this endpoint.
public sealed record ModelVersionItem(
    Guid Id,
    int Version,
    ModelVersionStatus Status,
    bool IsActive,
    bool Available,
    Guid? RunId,
    DateTimeOffset CreatedAt,
    Guid? CreatedBy,
    string Algorithm,
    ModelSettings Settings,
    JsonElement? Metrics,
    IReadOnlyList<string> GateReasons,
    int? TrainRowCount,
    int? FeedbackRowCount,
    string? DatasetSha256,
    string ModelSha256,
    DateTimeOffset? ActivatedAt,
    Guid? ActivatedBy)
{
    public static ModelVersionItem From(ModelVersion version, bool available) => new(
        version.Id, version.Version, version.Status, version.IsActive, available, version.RunId, version.CreatedAt, version.CreatedBy, version.Algorithm, version.Settings,
        ParseMetrics(version.Metrics), version.GateReasonList(), version.TrainRowCount, version.FeedbackRowCount, version.DatasetSha256,
        version.ModelSha256, version.ActivatedAt, version.ActivatedBy);

    // The column is jsonb, so the text is valid JSON; anything else is shown as no metrics.
    private static JsonElement? ParseMetrics(string? metrics)
    {
        if (string.IsNullOrWhiteSpace(metrics))
            return null;

        try
        {
            using var document = JsonDocument.Parse(metrics);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
