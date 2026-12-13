namespace CampusMarket.Api.Common.ML;

// Where a retraining runs: InProcess in a background service of the API (local, Development, integration tests),
// GitHubActions in the retrain.yml workflow (production on Render, which has too little memory and CPU).
public enum RetrainingExecutorKind
{
    InProcess,
    GitHubActions
}
