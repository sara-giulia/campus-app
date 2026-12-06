using System.Globalization;
using System.Text.Json;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.Search;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML;

// The seven models of the API and their state, for the admin (GET /api/v1/admin/ml/models).
// Loaded: Category and Spam when ActiveModelRegistry holds an active version, the other three .zip models when
// their file is in ml-models (both as MlModelsHealthCheck), the two ONNX models when their real service was
// registered (RegisteredOnnxModel). Metadata: the .json the training script writes next to each .zip, copied to
// ml-models by the csproj; only the algorithm, the training date and a few test metrics are read from it.
public sealed class MlModelCatalog(
    IOptions<MlOptions> options,
    IActiveModels activeModels,
    IEnumerable<RegisteredOnnxModel> onnxModels,
    ILogger<MlModelCatalog> logger) : IMlModelCatalog
{
    private sealed record Definition(string Key, string File, string? MetadataFile, bool Retrainable, string[] MetricNames);

    private static readonly Definition[] Definitions =
    [
        new(MlModelKeys.Category, "category-classification.zip", "category-classification.json", true,
            ["macroF1", "macroAccuracy", "accuracyAtMinConfidence"]),
        new(MlModelKeys.Spam, "spam-detection.zip", "spam-detection.json", true,
            ["f1AtThreshold", "auc", "precision"]),
        new(MlModelKeys.MessageSpam, "message-spam.zip", "message-spam.json", false,
            ["f1AtThreshold", "auc", "precision"]),
        new(MlModelKeys.PriceRegression, "price-regression.zip", "price-regression.json", false,
            ["mae", "mape", "r2"]),
        new(MlModelKeys.SimilarListings, "similar-listings.zip", "similar-listings.json", false,
            ["precisionAt5", "randomPrecisionAt5"]),
        new(MlModelKeys.PhotoCategory, $"photo-category/{ClipPhotoCategorySuggester.ModelFile}", null, false, []),
        new(MlModelKeys.SemanticSearch, $"semantic-search/{GemmaTextEmbedder.ModelFile}", null, false, []),
    ];

    private sealed record Metadata(string? Algorithm, DateTimeOffset? TrainedAt, IReadOnlyList<MlModelMetric> Metrics);

    private static readonly Metadata NoMetadata = new(null, null, []);

    public async Task<IReadOnlyList<MlModelStatus>> GetModelsAsync(CancellationToken ct)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, options.Value.ModelsPath);
        var registeredOnnx = onnxModels.Select(model => model.Key).ToHashSet(StringComparer.Ordinal);

        var models = new List<MlModelStatus>(Definitions.Length);
        foreach (var definition in Definitions)
        {
            var metadata = definition.MetadataFile is null
                ? NoMetadata
                : await ReadMetadataAsync(Path.Combine(folder, definition.MetadataFile), definition.MetricNames, ct);

            models.Add(new MlModelStatus(
                definition.Key,
                definition.File,
                IsLoaded(definition, folder, registeredOnnx),
                definition.Retrainable,
                metadata.Algorithm,
                metadata.TrainedAt,
                metadata.Metrics));
        }

        return models;
    }

    private bool IsLoaded(Definition definition, string folder, HashSet<string> registeredOnnx) => definition.Key switch
    {
        MlModelKeys.Category => activeModels.ActiveVersionId(MlModel.Category) is not null,
        MlModelKeys.Spam => activeModels.ActiveVersionId(MlModel.Spam) is not null,
        MlModelKeys.PhotoCategory or MlModelKeys.SemanticSearch => registeredOnnx.Contains(definition.Key),
        _ => File.Exists(Path.Combine(folder, definition.File)),
    };

    // A missing file, a file that cannot be read or is not JSON, or a field of the wrong type: that part is
    // simply empty. The admin page must never fail because of a metadata file.
    private async Task<Metadata> ReadMetadataAsync(string path, string[] metricNames, CancellationToken ct)
    {
        if (!File.Exists(path))
            return NoMetadata;

        // One return after the try: a return inside the await using block leaves a line no input reaches.
        Metadata metadata;
        try
        {
            await using var stream = File.OpenRead(path);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = document.RootElement;
            metadata = root.ValueKind == JsonValueKind.Object
                ? new Metadata(ReadString(root, "algorithm"), ReadMoment(root, "trainedAt"), ReadMetrics(root, metricNames))
                : NoMetadata;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.LogWarning(ex, "The ML metadata file {File} could not be read; its model is shown without metadata.",
                Path.GetFileName(path));
            metadata = NoMetadata;
        }

        return metadata;
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset? ReadMoment(JsonElement root, string name)
    {
        var text = ReadString(root, name);
        if (text is null)
            return null;

        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)
            ? moment
            : null;
    }

    private static List<MlModelMetric> ReadMetrics(JsonElement root, string[] names)
    {
        var metrics = new List<MlModelMetric>(names.Length);
        if (!root.TryGetProperty("testMetrics", out var testMetrics) || testMetrics.ValueKind != JsonValueKind.Object)
            return metrics;

        foreach (var name in names)
        {
            if (testMetrics.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.Number
                && value.TryGetDouble(out var number)
                && double.IsFinite(number))
            {
                metrics.Add(new MlModelMetric(name, number));
            }
        }

        return metrics;
    }
}
