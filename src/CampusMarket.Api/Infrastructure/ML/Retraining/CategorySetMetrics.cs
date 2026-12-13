namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// Category metrics on one set (non-spam rows), at the model's own minimum confidence.
public sealed record CategorySetMetrics(
    int Rows,
    double MicroAccuracy,
    double MacroF1,
    double AccuracyAtMinConfidence,
    double CoverageAtMinConfidence);
