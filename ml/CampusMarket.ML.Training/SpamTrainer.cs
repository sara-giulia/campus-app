using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Training.Evaluation;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

// Binary classification: is a listing spam? The pipeline itself (SDCA logistic regression on the two
// texts plus the price split into bins, trained on all rows) is SpamPipeline in CampusMarket.ML.Pipelines;
// this class trains it, measures it once on test and writes the report.
public sealed class SpamTrainer : IModelTrainer
{
    public string Name => "Spam detection (SDCA logistic regression)";

    public string ModelFileName => "spam-detection.zip";

    public TrainingResult Train(MLContext mlContext, IDataView trainData, IDataView validationData, IDataView testData)
    {
        var model = SpamPipeline.Fit(mlContext, trainData);
        var scored = model.Transform(testData);
        var metrics = mlContext.BinaryClassification.Evaluate(scored, labelColumnName: nameof(ListingRow.IsSpam));
        var report = SpamPipeline.Report(mlContext, scored);

        // Decision threshold chosen on validation, then measured once on test, on its own MLContext
        // (see CategoryTrainer: the shared one would hand different random seeds to later trainers).
        var selection = new MLContext(seed: DatasetSplit.Seed);
        var (validationTable, threshold) = SpamPipeline.ChooseThreshold(selection, model, validationData);
        var atThreshold = ClassificationReport.Binary(SpamPipeline.Predictions(selection, scored), threshold);

        // Explainability: the words that push the most towards spam and towards a normal listing.
        var topWords = FeatureWeights.ForSpam(model, trainData.Schema);

        var text =
            $"Accuracy:  {metrics.Accuracy:F3}{Environment.NewLine}" +
            $"AUC:       {metrics.AreaUnderRocCurve:F3}{Environment.NewLine}" +
            $"F1 score:  {metrics.F1Score:F3}{Environment.NewLine}" +
            $"Precision: {metrics.PositivePrecision:F3}{Environment.NewLine}" +
            $"Recall:    {metrics.PositiveRecall:F3}{Environment.NewLine}" +
            Environment.NewLine +
            ClassificationReport.ToMarkdown(report) + Environment.NewLine +
            Environment.NewLine +
            "Spam threshold, chosen on validation (best F1; the middle one when several tie):" + Environment.NewLine +
            ThresholdSelection.ToMarkdown(validationTable, threshold) + Environment.NewLine +
            FormattableString.Invariant($"On test at {threshold:0.00}: precision {atThreshold.Precision:0.000}, recall {atThreshold.Recall:0.000}, F1 {atThreshold.F1:0.000} (FP {atThreshold.FalsePositives}, FN {atThreshold.FalseNegatives}).") + Environment.NewLine +
            FormattableString.Invariant($"API setting: Ml:Spam:Threshold = {threshold:0.00}") + Environment.NewLine +
            Environment.NewLine +
            FeatureWeights.ToMarkdown(topWords);

        var structured = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["accuracy"] = metrics.Accuracy,
            ["auc"] = metrics.AreaUnderRocCurve,
            ["ece"] = report.Calibration.ExpectedCalibrationError,
            ["f1"] = metrics.F1Score,
            ["f1AtThreshold"] = atThreshold.F1,
            ["prAuc"] = report.PrAuc,
            ["precision"] = metrics.PositivePrecision,
            ["recall"] = metrics.PositiveRecall,
        };

        var settings = new Dictionary<string, double>(StringComparer.Ordinal) { ["threshold"] = threshold };

        return new TrainingResult(model, text, SpamPipeline.Algorithm, structured, settings);
    }
}
