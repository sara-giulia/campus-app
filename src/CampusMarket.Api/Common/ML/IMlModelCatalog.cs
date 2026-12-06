namespace CampusMarket.Api.Common.ML;

// Every ML model the API uses (the five ML.NET .zip models and the two ONNX models), read-only: whether it is
// loaded and what its training metadata (.json next to the model) says. The implementation
// (Infrastructure/ML/MlModelCatalog) knows the files; the handlers only see this interface.
public interface IMlModelCatalog
{
    /// <summary>
    /// The seven models, always in the same order. A missing or unreadable metadata file gives null/empty
    /// metadata for that model, never an exception.
    /// </summary>
    Task<IReadOnlyList<MlModelStatus>> GetModelsAsync(CancellationToken ct);
}

/// <param name="Key">Stable key of the model (MlModelKeys).</param>
/// <param name="File">The model file, relative to the API's ml-models folder.</param>
/// <param name="Loaded">Whether the API can predict with it now.</param>
/// <param name="Retrainable">True only for the models that have versions (Category and Spam).</param>
/// <param name="Algorithm">From the metadata .json; null when there is none.</param>
/// <param name="TrainedAt">From the metadata .json; null when there is none.</param>
/// <param name="Metrics">A few key test metrics from the metadata .json, in a fixed order; empty when there is none.</param>
public sealed record MlModelStatus(
    string Key,
    string File,
    bool Loaded,
    bool Retrainable,
    string? Algorithm,
    DateTimeOffset? TrainedAt,
    IReadOnlyList<MlModelMetric> Metrics);

/// <param name="Name">The metric's name as written in the metadata .json (macroF1, auc, mae, ...).</param>
public sealed record MlModelMetric(string Name, double Value);

public static class MlModelKeys
{
    public const string Category = "Category";
    public const string Spam = "Spam";
    public const string MessageSpam = "MessageSpam";
    public const string PriceRegression = "PriceRegression";
    public const string SimilarListings = "SimilarListings";
    public const string PhotoCategory = "PhotoCategory";
    public const string SemanticSearch = "SemanticSearch";
}
