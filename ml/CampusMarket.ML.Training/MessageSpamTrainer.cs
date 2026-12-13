using System.Globalization;
using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Training.Evaluation;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

// The spam model of the chat messages: the text through FeaturizeText (words, pairs of words and
// groups of three letters, lower case, no diacritics) and SDCA logistic regression, like the spam model
// of the listings, but trained on messages. Two thresholds, chosen on the predictions of the 5 folds
// (each fold scored by a model trained without it):
//  - threshold: from here the message is shown with a warning; the best F0.5, which counts precision
//    twice as much as recall: a warning on a normal message between two students hurts the chat, and
//    the clear scams (a link, card data, money in advance) are also caught by the rules in the API;
//  - blockThreshold: from here the message is not sent at all; the smallest threshold, not below the
//    first one, at which no normal message of the folds would be blocked.
// The saved model is then trained on all the training rows and measured once on test.
public static class MessageSpamTrainer
{
    public const string ModelFileName = "message-spam.zip";
    public const string Name = "Message spam detection (SDCA logistic regression)";

    public static IEstimator<ITransformer> Pipeline(MLContext mlContext) =>
        mlContext.Transforms.Text.FeaturizeText("Features", nameof(MessageRow.Text))
            .Append(mlContext.BinaryClassification.Trainers.SdcaLogisticRegression(
                new Microsoft.ML.Trainers.SdcaLogisticRegressionBinaryTrainer.Options
                {
                    LabelColumnName = nameof(MessageRow.IsSpam),
                    FeatureColumnName = "Features",
                    NumberOfThreads = 1,
                }));

    public static TrainingResult Train(MLContext mlContext, IDataView data, MessageSplit split)
    {
        var crossValidated = new List<ClassificationReport.BinaryPrediction>();
        for (var fold = 0; fold < MessageSplit.FoldCount; fold++)
        {
            var (train, held) = split.Fold(mlContext, data, fold);
            crossValidated.AddRange(SpamPipeline.Predictions(mlContext, Pipeline(mlContext).Fit(train).Transform(held)));
        }

        var table = ThresholdSelection.SpamTable(crossValidated, ThresholdSelection.SpamCandidates);
        var threshold = ChooseWarningThreshold(table);
        var blockThreshold = ChooseBlockThreshold(table, threshold);
        var cvAtThreshold = ClassificationReport.Binary(crossValidated, threshold);

        var model = Pipeline(mlContext).Fit(split.Training(mlContext, data));
        var scored = model.Transform(split.Test(mlContext, data));
        var metrics = mlContext.BinaryClassification.Evaluate(scored, labelColumnName: nameof(MessageRow.IsSpam));
        var testPredictions = SpamPipeline.Predictions(mlContext, scored);
        var report = ClassificationReport.Binary(testPredictions);
        var atThreshold = ClassificationReport.Binary(testPredictions, threshold);
        var atBlock = ClassificationReport.Binary(testPredictions, blockThreshold);

        var text =
            $"Test, at the model's own 0.5:{Environment.NewLine}" +
            ClassificationReport.ToMarkdown(report) + Environment.NewLine +
            Environment.NewLine +
            "Thresholds, chosen on the 5 folds (warning: best F0.5; block: no normal message blocked):" + Environment.NewLine +
            ThresholdSelection.ToMarkdown(table, threshold) + Environment.NewLine +
            FormattableString.Invariant($"Folds at {threshold:0.00}: precision {cvAtThreshold.Precision:0.000}, recall {cvAtThreshold.Recall:0.000}, F1 {cvAtThreshold.F1:0.000}.") + Environment.NewLine +
            FormattableString.Invariant($"Test at {threshold:0.00} (warning): precision {atThreshold.Precision:0.000}, recall {atThreshold.Recall:0.000}, F1 {atThreshold.F1:0.000} (FP {atThreshold.FalsePositives}, FN {atThreshold.FalseNegatives}).") + Environment.NewLine +
            FormattableString.Invariant($"Test at {blockThreshold:0.00} (block): recall {atBlock.Recall:0.000}, normal messages blocked {atBlock.FalsePositives}.") + Environment.NewLine +
            FormattableString.Invariant($"API settings: Ml:MessageSpam:Threshold = {threshold:0.00}, Ml:MessageSpam:BlockThreshold = {blockThreshold:0.00}");

        var structured = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["accuracy"] = metrics.Accuracy,
            ["auc"] = metrics.AreaUnderRocCurve,
            ["cvF1AtThreshold"] = cvAtThreshold.F1,
            ["ece"] = report.Calibration.ExpectedCalibrationError,
            ["f1"] = metrics.F1Score,
            ["f1AtThreshold"] = atThreshold.F1,
            ["prAuc"] = report.PrAuc,
            ["precision"] = metrics.PositivePrecision,
            ["recall"] = metrics.PositiveRecall,
            ["recallAtBlock"] = atBlock.Recall,
        };

        var settings = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["blockThreshold"] = blockThreshold,
            ["threshold"] = threshold,
        };

        return new TrainingResult(model, text, "SDCA logistic regression", structured, settings);
    }

    // The candidate with the best F0.5 = 1.25·P·R / (0.25·P + R); the middle one when several tie.
    public static double ChooseWarningThreshold(IReadOnlyList<ThresholdSelection.SpamRow> table)
    {
        static double F05(ThresholdSelection.SpamRow r) =>
            r.Precision + r.Recall == 0 ? 0 : 1.25 * r.Precision * r.Recall / (0.25 * r.Precision + r.Recall);

        var best = table.Max(F05);
        var tied = table.Where(r => Math.Abs(F05(r) - best) < 1e-12).OrderBy(r => r.Threshold).ToList();
        return tied[(tied.Count - 1) / 2].Threshold;
    }

    // The smallest candidate at or above the warning threshold that blocks no normal message of the
    // folds; the highest candidate when every one would block some.
    public static double ChooseBlockThreshold(IReadOnlyList<ThresholdSelection.SpamRow> table, double warningThreshold)
    {
        var safe = table.Where(r => r.Threshold >= warningThreshold - 1e-9 && r.FalsePositives == 0)
            .OrderBy(r => r.Threshold)
            .FirstOrDefault();
        return safe?.Threshold ?? table.Max(r => r.Threshold);
    }
}
