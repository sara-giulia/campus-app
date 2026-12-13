using System.Text.Json;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Features.Admin.Retraining;

// One run as the Admin page shows it (polled while Queued or Running). ExampleCounts is the JSON the worker saved
// when the run started (examples per model and label, train and holdout). RequestedBy is a member id: no names or
// emails leave this endpoint. Models says, once the run started, which models it trained and which it skipped (with
// the reason). Versions is filled only by GET /runs/{id}: what the run produced and the gate result.
public sealed record RetrainingRunItem(
    Guid Id,
    RetrainingRunStatus Status,
    RetrainingStage? Stage,
    int Progress,
    Guid RequestedBy,
    DateTimeOffset RequestedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    string? Error,
    JsonElement? ExampleCounts,
    IReadOnlyList<RetrainingRunModel> Models,
    IReadOnlyList<RetrainingRunVersion>? Versions = null)
{
    public static RetrainingRunItem From(RetrainingRun run, IReadOnlyList<RetrainingRunVersion>? versions = null) => new(
        run.Id, run.Status, run.Stage, run.Progress, run.RequestedBy, run.RequestedAt, run.StartedAt, run.FinishedAt,
        run.Error, ParseJson(run.ExampleCounts), RetrainingRunModel.From(run.ExampleCounts), versions);

    // The column is jsonb, so the text is valid JSON; anything else is shown as nothing.
    private static JsonElement? ParseJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

// A version the run created: Accepted (it can be activated with POST .../activate) or Rejected (with the reasons).
public sealed record RetrainingRunVersion(
    Guid Id,
    MlModel Model,
    int Version,
    ModelVersionStatus Status,
    bool IsActive,
    ModelSettings Settings,
    IReadOnlyList<string> GateReasons)
{
    public static RetrainingRunVersion From(ModelVersion version) =>
        new(version.Id, version.Model, version.Version, version.Status, version.IsActive, version.Settings, version.GateReasonList());
}

// One model of the run: Trained, or skipped because it did not have enough feedback (SkipReason). Empty while the run
// is Queued (the worker decides when it starts, on the examples it reads).
public sealed record RetrainingRunModel(MlModel Model, bool Trained, string? SkipReason)
{
    public static IReadOnlyList<RetrainingRunModel> From(string? exampleCounts)
    {
        var counts = RetrainingExampleCounts.FromJson(exampleCounts);
        return counts is null
            ? []
            : Enum.GetValues<MlModel>()
                .Select(m => new RetrainingRunModel(m, counts.For(m).Trained, counts.For(m).SkipReason))
                .ToList();
    }
}
