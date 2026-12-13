namespace CampusMarket.Api.Domain.ModelVersions;

// The metrics the gate compares for the Category model, measured in the same run, with the same code, for the
// active version and for the candidate: V = the validation part of listings.csv (DatasetSplit), E = external.csv.
// Only the non-spam rows count. AccuracyAtMinConfidence is measured at the model's own minimum confidence.
public sealed record CategoryGateMetrics(
    double ValidationMicroAccuracy,
    double ValidationMacroF1,
    double ValidationAccuracyAtMinConfidence,
    double ExternalMicroAccuracy);
