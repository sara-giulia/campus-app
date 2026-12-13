namespace CampusMarket.Api.Domain.ModelVersions;

// The metrics the gate compares for the Spam model (all rows), each model at its own threshold.
public sealed record SpamGateMetrics(
    double ValidationAuc,
    double ValidationF1AtThreshold,
    int ExternalFalsePositives,
    int ExternalFalseNegatives,
    double ExternalF1AtThreshold);
