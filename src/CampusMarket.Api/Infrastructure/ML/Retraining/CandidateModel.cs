using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.ML;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// A model trained by the run, ready to be saved as a version: the .zip, its threshold chosen on validation, and
// what it was trained on.
public sealed record CandidateModel(
    MlModel Model,
    ITransformer Transformer,
    byte[] Content,
    string Algorithm,
    ModelSettings Settings,
    int TrainRowCount,
    int FeedbackRowCount,
    string DatasetSha256);
