namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// The metrics of one model (the active version or the candidate) on every set of the run:
// validation (V, gate), external (E, gate), feedback holdout (F, reported only) and test (reported only).
public sealed record CategoryEvaluation(
    double MinConfidence,
    CategorySetMetrics Validation,
    CategorySetMetrics External,
    CategorySetMetrics FeedbackHoldout,
    CategorySetMetrics Test);
