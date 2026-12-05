namespace CampusMarket.Api.Features.Admin.ModelCatalog.GetMlModels;

// The seven models in a fixed order: Category, Spam, MessageSpam, PriceRegression, SimilarListings,
// PhotoCategory, SemanticSearch. Algorithm, TrainedAt and Metrics come from the model's metadata .json:
// null/empty when it has none (the two ONNX models) or when it cannot be read.
public sealed record GetMlModelsResponse(IReadOnlyList<MlModelItem> Items);

public sealed record MlModelItem(
    string Key,
    string File,
    bool Loaded,
    bool Retrainable,
    string? Algorithm,
    DateTimeOffset? TrainedAt,
    IReadOnlyList<MlModelMetricItem> Metrics);

public sealed record MlModelMetricItem(string Name, double Value);
