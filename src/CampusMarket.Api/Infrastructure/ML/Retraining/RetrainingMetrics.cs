using CampusMarket.ML.Pipelines;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

// Plain computations on (actual, predicted, probability) rows, the same for the active model and the candidate.
public static class RetrainingMetrics
{
    public static CategorySetMetrics Category(IReadOnlyList<ClassificationReport.MulticlassPrediction> predictions, double minConfidence)
    {
        if (predictions.Count == 0)
            return new CategorySetMetrics(0, 0, 0, 0, 0);

        var labels = predictions.SelectMany(p => new[] { p.Actual, p.Predicted })
            .Distinct(StringComparer.Ordinal)
            .OrderBy(l => l, StringComparer.Ordinal)
            .ToList();
        var report = ClassificationReport.Multiclass(predictions, labels);
        var atMin = ThresholdSelection.ConfidenceTable(predictions, [minConfidence]).Single();
        return new CategorySetMetrics(predictions.Count, report.Accuracy, report.MacroF1, atMin.Accuracy, atMin.Coverage);
    }

    public static SpamSetMetrics Spam(IReadOnlyList<ClassificationReport.BinaryPrediction> predictions, double threshold)
    {
        if (predictions.Count == 0)
            return new SpamSetMetrics(0, null, 0, 0, 0, 0, 0, 0, 0);

        var report = ClassificationReport.Binary(predictions, threshold);
        return new SpamSetMetrics(
            predictions.Count, Auc(predictions), report.PrAuc, report.Accuracy, report.Precision, report.Recall,
            report.F1, report.FalsePositives, report.FalseNegatives);
    }

    /// <summary>
    /// Area under the ROC curve (Mann-Whitney U): the chance that a random spam row gets a higher probability than a
    /// random good row, ties counting half. Null when one of the two classes is missing.
    /// </summary>
    public static double? Auc(IReadOnlyList<ClassificationReport.BinaryPrediction> predictions)
    {
        var positives = predictions.Count(p => p.Actual);
        var negatives = predictions.Count - positives;
        if (positives == 0 || negatives == 0)
            return null;

        // Average rank of each group of equal probabilities (ranks start at 1).
        double rankSumOfPositives = 0;
        var rank = 1;
        foreach (var group in predictions.GroupBy(p => p.Probability).OrderBy(g => g.Key))
        {
            var size = group.Count();
            var averageRank = rank + (size - 1) / 2.0;
            rankSumOfPositives += averageRank * group.Count(p => p.Actual);
            rank += size;
        }

        return (rankSumOfPositives - positives * (positives + 1) / 2.0) / ((double)positives * negatives);
    }
}
