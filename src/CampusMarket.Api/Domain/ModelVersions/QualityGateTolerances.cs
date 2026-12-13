namespace CampusMarket.Api.Domain.ModelVersions;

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
