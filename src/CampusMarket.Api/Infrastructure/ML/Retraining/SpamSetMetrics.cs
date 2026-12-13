namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// Spam metrics on one set (all rows), at the model's own threshold. Auc is null when the set has only one class
// (the feedback holdout can be all spam).
public sealed record SpamSetMetrics(
    int Rows,
    double? Auc,
    double PrAuc,
    double Accuracy,
    double Precision,
    double Recall,
    double F1AtThreshold,
    int FalsePositives,
    int FalseNegatives);
