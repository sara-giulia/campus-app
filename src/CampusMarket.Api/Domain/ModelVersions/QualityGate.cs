using System.Globalization;

namespace CampusMarket.Api.Domain.ModelVersions;

// The metrics the gate compares for the Category model, measured in the same run, with the same code, for the
// active version and for the candidate: V = the validation part of listings.csv (DatasetSplit), E = external.csv.
// Only the non-spam rows count. AccuracyAtMinConfidence is measured at the model's own minimum confidence.
public sealed record CategoryGateMetrics(
    double ValidationMicroAccuracy,
    double ValidationMacroF1,
    double ValidationAccuracyAtMinConfidence,
    double ExternalMicroAccuracy);

// The metrics the gate compares for the Spam model (all rows), each model at its own threshold.
public sealed record SpamGateMetrics(
    double ValidationAuc,
    double ValidationF1AtThreshold,
    int ExternalFalsePositives,
    int ExternalFalseNegatives,
    double ExternalF1AtThreshold);

// The tolerances of the gate (section 3 of the retraining plan). The drops exist because of noise: external.csv
// has 122 rows, so one row is about one percentage point. Can be changed with Ml:Retraining:Gate.
public sealed class QualityGateTolerances
{
    // Category, on V: micro accuracy and macro-F1 may drop at most this much below the active version.
    public double CategoryValidationMicroAccuracyDrop { get; set; } = 0.005;
    public double CategoryValidationMacroF1Drop { get; set; } = 0.01;
    // Category, on V: the suggestions shown (confidence >= MinConfidence) must be right this often
    // (ThresholdSelection.TargetAccuracy).
    public double CategoryMinAccuracyAtMinConfidence { get; set; } = 0.90;
    // Category, on E: at most about one row out of 102 worse.
    public double CategoryExternalMicroAccuracyDrop { get; set; } = 0.01;
    // Category, on V: absolute floor (the same as the ML quality tests).
    public double CategoryMinValidationMicroAccuracy { get; set; } = 0.80;

    // Spam, on V: AUC and F1 at the threshold, relative to the active version and absolute (as the ML quality tests).
    public double SpamValidationAucDrop { get; set; } = 0.005;
    public double SpamMinValidationAuc { get; set; } = 0.95;
    public double SpamValidationF1Drop { get; set; } = 0.01;
    public double SpamMinValidationF1 { get; set; } = 0.84;
    // Spam, on E: good listings flagged may not grow, spam missed may grow by at most one (out of 20), F1 may drop 0.02.
    public int SpamExternalExtraFalsePositives { get; set; }
    public int SpamExternalExtraFalseNegatives { get; set; } = 1;
    public double SpamExternalF1Drop { get; set; } = 0.02;
}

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
        var t = Tolerances;
        var reasons = new List<string>();
        AtLeast(reasons, "V.microAccuracy", candidate.ValidationMicroAccuracy,
            current.ValidationMicroAccuracy - t.CategoryValidationMicroAccuracyDrop, "the active version");
        AtLeast(reasons, "V.macroF1", candidate.ValidationMacroF1,
            current.ValidationMacroF1 - t.CategoryValidationMacroF1Drop, "the active version");
        AtLeast(reasons, "V.accuracyAtMinConfidence", candidate.ValidationAccuracyAtMinConfidence,
            t.CategoryMinAccuracyAtMinConfidence, "the minimum");
        AtLeast(reasons, "E.microAccuracy", candidate.ExternalMicroAccuracy,
            current.ExternalMicroAccuracy - t.CategoryExternalMicroAccuracyDrop, "the active version");
        AtLeast(reasons, "V.microAccuracy", candidate.ValidationMicroAccuracy,
            t.CategoryMinValidationMicroAccuracy, "the minimum");
        return reasons;
    }

    public IReadOnlyList<string> EvaluateSpam(SpamGateMetrics current, SpamGateMetrics candidate)
    {
        var t = Tolerances;
        var reasons = new List<string>();
        AtLeast(reasons, "V.auc", candidate.ValidationAuc,
            current.ValidationAuc - t.SpamValidationAucDrop, "the active version");
        AtLeast(reasons, "V.auc", candidate.ValidationAuc, t.SpamMinValidationAuc, "the minimum");
        AtLeast(reasons, "V.f1AtThreshold", candidate.ValidationF1AtThreshold,
            current.ValidationF1AtThreshold - t.SpamValidationF1Drop, "the active version");
        AtLeast(reasons, "V.f1AtThreshold", candidate.ValidationF1AtThreshold, t.SpamMinValidationF1, "the minimum");
        AtMost(reasons, "E.falsePositives", candidate.ExternalFalsePositives,
            current.ExternalFalsePositives + t.SpamExternalExtraFalsePositives);
        AtMost(reasons, "E.falseNegatives", candidate.ExternalFalseNegatives,
            current.ExternalFalseNegatives + t.SpamExternalExtraFalseNegatives);
        AtLeast(reasons, "E.f1AtThreshold", candidate.ExternalF1AtThreshold,
            current.ExternalF1AtThreshold - t.SpamExternalF1Drop, "the active version");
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
