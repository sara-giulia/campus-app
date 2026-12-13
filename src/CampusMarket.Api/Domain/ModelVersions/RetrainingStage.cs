namespace CampusMarket.Api.Domain.ModelVersions;

// The step a Running run is on. Stored by name (string).
public enum RetrainingStage
{
    Loading,
    TrainingCategory,
    EvaluatingCategory,
    TrainingSpam,
    EvaluatingSpam,
    Saving
}
