using System.Text;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.ML.Versions;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Model versions for the tests. A valid model is the file the API ships (ml-models next to the test binaries),
// so an Accepted version can really be loaded; an invalid one is bytes that are not a model, with their own
// SHA-256 so the artifact still matches its version and the failure happens when ML.NET loads it.
public static class TestModelVersions
{
    public static readonly Guid RunId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid CreatedBy = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    // A SHA-256 that no shipped file has: the file of an older deploy.
    public static readonly string StaleSha = new('a', 64);

    private static readonly string DatasetSha = new('d', 64);

    public static string ShippedPath(MlModel model) =>
        Path.Combine(AppContext.BaseDirectory, "ml-models", ShippedModels.FileName(model));

    public static byte[] ShippedBytes(MlModel model) => File.ReadAllBytes(ShippedPath(model));

    public static string ShippedSha(MlModel model) => ModelArtifact.Sha256Of(ShippedBytes(model));

    public static byte[] CorruptBytes() => Encoding.UTF8.GetBytes("this is not an ML.NET model");

    public static ModelVersion Accepted(MlModel model, int version, byte[] content, ModelSettings settings) =>
        ModelVersion.CreateTrained(Trained(model, version, content, settings), []).Value;

    public static ModelVersion Rejected(MlModel model, int version) =>
        ModelVersion.CreateTrained(
            Trained(model, version, ShippedBytes(model), ModelSettings.None),
            ["Macro F1 0.41 is below the active version's 0.62"]).Value;

    public static ModelArtifact ArtifactOf(ModelVersion version, byte[] content) =>
        ModelArtifact.Create(version, content).Value;

    private static TrainedModel Trained(MlModel model, int version, byte[] content, ModelSettings settings) =>
        new(model, version, RunId, CreatedBy, CreatedAt.AddHours(version), "SdcaMaximumEntropy", settings,
            """{"candidate":{"macroF1":0.71},"active":{"macroF1":0.62}}""",
            TrainRowCount: 1200, FeedbackRowCount: 40, DatasetSha256: DatasetSha,
            ModelSha256: ModelArtifact.Sha256Of(content));
}
