namespace CampusMarket.Api.Infrastructure.ML.Retraining;

public sealed record SpamEvaluation(
    double Threshold,
    SpamSetMetrics Validation,
    SpamSetMetrics External,
    SpamSetMetrics FeedbackHoldout,
    SpamSetMetrics Test);
