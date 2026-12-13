using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// One feedback example as the retraining uses it (a copy of the TrainingExample, no tracking).
public sealed record FeedbackExample(Guid ListingId, MlModel Model, string Title, string? Description, decimal? Price, string Label);
