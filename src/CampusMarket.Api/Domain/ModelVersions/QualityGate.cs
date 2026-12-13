using System.Globalization;

namespace CampusMarket.Api.Domain.ModelVersions;

// Decides whether a retrained model may become a version that can be activated (Accepted) or not (Rejected).
// Pure: it only compares numbers measured elsewhere, so it has no ML.NET dependency and every rule can be tested.
// Every failed rule gives one reason such as "E.microAccuracy 0.598 < 0.608"; no reasons means the candidate passed.
public sealed class QualityGate(QualityGateTolerances tolerances)
{
    // Doubles measured on the same rows can differ in the last bits; a value this close to the limit is on it.
    private const double Epsilon = 1e-9;

    public QualityGateTolerances Tolerances { get; } = tolerances;

    public IReadOnlyList<string> EvaluateCategory(CategoryGateMetrics current, CategoryGateMetrics candidate)
    {
        var gateTolerances = Tolerances;
        var reasons = new List<string>();
        AtLeast(reasons, "V.microAccuracy", candidate.ValidationMicroAccuracy,
            current.ValidationMicroAccuracy - gateTolerances.CategoryValidationMicroAccuracyDrop, "the active version");
        AtLeast(reasons, "V.macroF1", candidate.ValidationMacroF1,
            current.ValidationMacroF1 - gateTolerances.CategoryValidationMacroF1Drop, "the active version");
        AtLeast(reasons, "V.accuracyAtMinConfidence", candidate.ValidationAccuracyAtMinConfidence,
            gateTolerances.CategoryMinAccuracyAtMinConfidence, "the minimum");
        AtLeast(reasons, "E.microAccuracy", candidate.ExternalMicroAccuracy,
            current.ExternalMicroAccuracy - gateTolerances.CategoryExternalMicroAccuracyDrop, "the active version");
        AtLeast(reasons, "V.microAccuracy", candidate.ValidationMicroAccuracy,
            gateTolerances.CategoryMinValidationMicroAccuracy, "the minimum");
        return reasons;
    }

    public IReadOnlyList<string> EvaluateSpam(SpamGateMetrics current, SpamGateMetrics candidate)
    {
        var gateTolerances = Tolerances;
        var reasons = new List<string>();
        AtLeast(reasons, "V.auc", candidate.ValidationAuc,
            current.ValidationAuc - gateTolerances.SpamValidationAucDrop, "the active version");
        AtLeast(reasons, "V.auc", candidate.ValidationAuc, gateTolerances.SpamMinValidationAuc, "the minimum");
        AtLeast(reasons, "V.f1AtThreshold", candidate.ValidationF1AtThreshold,
            current.ValidationF1AtThreshold - gateTolerances.SpamValidationF1Drop, "the active version");
        AtLeast(reasons, "V.f1AtThreshold", candidate.ValidationF1AtThreshold, gateTolerances.SpamMinValidationF1, "the minimum");
        AtMost(reasons, "E.falsePositives", candidate.ExternalFalsePositives,
            current.ExternalFalsePositives + gateTolerances.SpamExternalExtraFalsePositives);
        AtMost(reasons, "E.falseNegatives", candidate.ExternalFalseNegatives,
            current.ExternalFalseNegatives + gateTolerances.SpamExternalExtraFalseNegatives);
        AtLeast(reasons, "E.f1AtThreshold", candidate.ExternalF1AtThreshold,
            current.ExternalF1AtThreshold - gateTolerances.SpamExternalF1Drop, "the active version");
        return reasons;
    }

    // NaN never passes (the comparison is false).
    private static void AtLeast(List<string> reasons, string metric, double value, double limit, string against)
    {
        if (!(value >= limit - Epsilon))
            reasons.Add(string.Create(CultureInfo.InvariantCulture,
                $"{metric} {value:0.000} < {limit:0.000} ({against})"));
    }

    private static void AtMost(List<string> reasons, string metric, int value, int limit)
    {
        if (value > limit)
            reasons.Add(string.Create(CultureInfo.InvariantCulture,
                $"{metric} {value} > {limit} (the active version)"));
    }
}
