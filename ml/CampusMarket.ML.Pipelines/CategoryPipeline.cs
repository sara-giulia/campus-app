using Microsoft.ML;
using Microsoft.ML.Trainers;

namespace CampusMarket.ML.Pipelines;

// The category model: multiclass SDCA (maximum entropy) on the non-spam rows only. Spam rows have a
// category, but their text has nothing to do with it and would only add noise.
// Features: Title and Description through FeaturizeText. Label: Category.
//
// The Category -> key mapping is fitted on its own and is NOT part of the saved model, so the model
// only needs Title and Description at prediction time. The saved model ends with MapKeyToValue, so
// PredictedLabel is the category name ("Textbook", ...) and Score holds one probability per category.
//
// Reproducibility: every component created on an MLContext draws a seed from its random generator, so
// the models only stay the same when the calls happen in the same order. Callers filter the rows with
// WithoutSpam (train first, then the other parts they need), then call Fit; the threshold is chosen on
// a separate MLContext so the shared one is not touched.
public static class CategoryPipeline
{
    public const string Algorithm = "SDCA maximum entropy";

    public const string LabelColumn = "Label";

    // LabelMap turns Category into the key column "Label" (needed to fit and to evaluate);
    // Model is what gets saved and what the API uses.
    public sealed record FittedModel(ITransformer LabelMap, ITransformer Model);

    public static IDataView WithoutSpam(MLContext mlContext, IDataView data) =>
        mlContext.Data.FilterByCustomPredicate<ListingRow>(data, row => row.IsSpam);

    // The estimator, without the label mapping.
    public static IEstimator<ITransformer> Build(MLContext mlContext) =>
        mlContext.Transforms.Text.FeaturizeText("TitleFeatures", nameof(ListingRow.Title))
            .Append(mlContext.Transforms.Text.FeaturizeText("DescriptionFeatures", nameof(ListingRow.Description)))
            .Append(mlContext.Transforms.Concatenate("Features", "TitleFeatures", "DescriptionFeatures"))
            .Append(mlContext.MulticlassClassification.Trainers.SdcaMaximumEntropy(
                new SdcaMaximumEntropyMulticlassTrainer.Options
                {
                    LabelColumnName = LabelColumn,
                    FeatureColumnName = "Features",
                    NumberOfThreads = 1,
                }))
            .Append(mlContext.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

    // trainNonSpam: the training rows already passed through WithoutSpam.
    public static FittedModel Fit(MLContext mlContext, IDataView trainNonSpam)
    {
        var labelMap = mlContext.Transforms.Conversion
            .MapValueToKey(LabelColumn, nameof(ListingRow.Category))
            .Fit(trainNonSpam);

        var pipeline = Build(mlContext);
        var model = pipeline.Fit(labelMap.Transform(trainNonSpam));
        return new FittedModel(labelMap, model);
    }

    // Scores non-spam rows with the label column present, ready for Evaluate, Report and Predictions.
    public static IDataView Score(FittedModel fitted, IDataView nonSpam) =>
        fitted.Model.Transform(fitted.LabelMap.Transform(nonSpam));

    // The minimum confidence, chosen on the validation part (all rows; spam is filtered out here).
    // selection should be its own MLContext, not the one the models are trained on.
    public static (IReadOnlyList<ThresholdSelection.ConfidenceRow> Table, double MinConfidence) ChooseMinConfidence(
        MLContext selection,
        ITransformer model,
        IDataView validationData)
    {
        var table = ThresholdSelection.ConfidenceTable(
            Predictions(selection, model.Transform(WithoutSpam(selection, validationData))), ThresholdSelection.CategoryCandidates);
        return (table, ThresholdSelection.ChooseMinConfidence(table));
    }

    // Confusion matrix, per-class metrics, macro-F1 and calibration on the scored rows.
    // The confidence of a row is the probability of the class the model chose.
    public static ClassificationReport.MulticlassReport Report(MLContext mlContext, IDataView scored, IDataView trainNonSpam)
    {
        var labels = mlContext.Data.CreateEnumerable<ListingRow>(trainNonSpam, reuseRowObject: false)
            .Select(r => r.Category)
            .Distinct()
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToList();

        return ClassificationReport.Multiclass(Predictions(mlContext, scored), labels);
    }

    // (true category, predicted category, probability of the predicted category) for every scored row.
    public static List<ClassificationReport.MulticlassPrediction> Predictions(MLContext mlContext, IDataView scored) =>
        mlContext.Data.CreateEnumerable<ScoredRow>(scored, reuseRowObject: false)
            .Select(r => new ClassificationReport.MulticlassPrediction(r.Category, r.PredictedLabel, r.Score.Max()))
            .ToList();

    private sealed class ScoredRow
    {
        public string Category { get; set; } = string.Empty;

        public string PredictedLabel { get; set; } = string.Empty;

        public float[] Score { get; set; } = [];
    }
}
