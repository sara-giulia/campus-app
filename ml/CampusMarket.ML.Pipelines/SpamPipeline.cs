using Microsoft.ML;
using Microsoft.ML.Trainers;

namespace CampusMarket.ML.Pipelines;

// The spam model of the listings: binary SDCA logistic regression on all rows (spam and not spam).
// Spam has its own words (links, phone numbers, "!!!") and absurd prices (1 leu or tens of thousands),
// so the features are the two texts plus the price split into bins. The label is IsSpam itself, so the
// saved model does not need an IsSpam column at prediction time.
//
// Reproducibility: as for CategoryPipeline, the calls on the shared MLContext must keep their order;
// the threshold is chosen on a separate MLContext.
public static class SpamPipeline
{
    public const string Algorithm = "SDCA logistic regression";

    public static IEstimator<ITransformer> Build(MLContext mlContext) =>
        mlContext.Transforms.Text.FeaturizeText("TitleFeatures", nameof(ListingRow.Title))
            .Append(mlContext.Transforms.Text.FeaturizeText("DescriptionFeatures", nameof(ListingRow.Description)))
            .Append(mlContext.Transforms.NormalizeBinning("PriceFeatures", nameof(ListingRow.Price), maximumBinCount: 20))
            .Append(mlContext.Transforms.Concatenate("Features", "TitleFeatures", "DescriptionFeatures", "PriceFeatures"))
            .Append(mlContext.BinaryClassification.Trainers.SdcaLogisticRegression(
                new SdcaLogisticRegressionBinaryTrainer.Options
                {
                    LabelColumnName = nameof(ListingRow.IsSpam),
                    FeatureColumnName = "Features",
                    NumberOfThreads = 1,
                }));

    public static ITransformer Fit(MLContext mlContext, IDataView trainData) =>
        Build(mlContext).Fit(trainData);

    // The decision threshold, chosen on the validation part (best F1; the middle one when several tie).
    // selection should be its own MLContext, not the one the models are trained on.
    public static (IReadOnlyList<ThresholdSelection.SpamRow> Table, double Threshold) ChooseThreshold(
        MLContext selection,
        ITransformer model,
        IDataView validationData)
    {
        var table = ThresholdSelection.SpamTable(
            Predictions(selection, model.Transform(validationData)), ThresholdSelection.SpamCandidates);
        return (table, ThresholdSelection.ChooseSpamThreshold(table));
    }

    // Precision, recall, F1, PR-AUC and calibration of P(spam) on the scored rows,
    // with the model's own decision threshold (0.5).
    public static ClassificationReport.BinaryReport Report(MLContext mlContext, IDataView scored) =>
        ClassificationReport.Binary(Predictions(mlContext, scored));

    // (is it spam, probability of spam) for every scored row.
    public static List<ClassificationReport.BinaryPrediction> Predictions(MLContext mlContext, IDataView scored) =>
        mlContext.Data.CreateEnumerable<ScoredRow>(scored, reuseRowObject: false)
            .Select(r => new ClassificationReport.BinaryPrediction(r.IsSpam, r.Probability))
            .ToList();

    private sealed class ScoredRow
    {
        public bool IsSpam { get; set; }

        public float Probability { get; set; }
    }
}
