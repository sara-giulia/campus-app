using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Training.Evaluation;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

// Category classification trainer (B4). The pipeline itself (multiclass SDCA maximum entropy on the
// non-spam rows, Title and Description through FeaturizeText) is CategoryPipeline in
// CampusMarket.ML.Pipelines; this class trains it, measures it once on test and writes the report.
public sealed class CategoryTrainer : IModelTrainer
{
    public string Name => "Category classification (SDCA maximum entropy)";

    public string ModelFileName => "category-classification.zip";

    public TrainingResult Train(MLContext mlContext, IDataView trainData, IDataView validationData, IDataView testData)
    {
        // The order of the calls on mlContext is the one the committed models were trained with
        // (both filters, then the label map, then the pipeline): see CategoryPipeline.
        var trainNonSpam = CategoryPipeline.WithoutSpam(mlContext, trainData);
        var testNonSpam = CategoryPipeline.WithoutSpam(mlContext, testData);

        var fitted = CategoryPipeline.Fit(mlContext, trainNonSpam);
        var model = fitted.Model;

        var scored = CategoryPipeline.Score(fitted, testNonSpam);
        var metrics = mlContext.MulticlassClassification.Evaluate(scored, labelColumnName: CategoryPipeline.LabelColumn);

        var report = CategoryPipeline.Report(mlContext, scored, trainNonSpam);

        // Minimum confidence chosen on validation, then measured once on test. The validation work uses
        // its own MLContext: every component created on the shared one draws from its random generator,
        // which would change the models trained after this one.
        var selection = new MLContext(seed: DatasetSplit.Seed);
        var (validationTable, minConfidence) = CategoryPipeline.ChooseMinConfidence(selection, model, validationData);
        var onTest = ThresholdSelection.ConfidenceTable(CategoryPipeline.Predictions(selection, scored), [minConfidence]).Single();

        // Explainability: the words with the biggest weight for each category.
        var topWords = FeatureWeights.ForCategory(model, fitted.LabelMap.Transform(trainNonSpam).Schema);

        var text =
            $"Micro accuracy: {metrics.MicroAccuracy:0.000}" + Environment.NewLine +
            $"Macro accuracy: {metrics.MacroAccuracy:0.000}" + Environment.NewLine +
            $"Log loss:       {metrics.LogLoss:0.000}" + Environment.NewLine +
            Environment.NewLine +
            ClassificationReport.ToMarkdown(report) + Environment.NewLine +
            Environment.NewLine +
            FormattableString.Invariant($"Minimum confidence, chosen on validation (smallest threshold whose shown suggestions are right at least {ThresholdSelection.TargetAccuracy:0%} of the time):") + Environment.NewLine +
            ThresholdSelection.ToMarkdown(validationTable, minConfidence) + Environment.NewLine +
            FormattableString.Invariant($"On test at {minConfidence:0.00}: {onTest.Coverage:0.0%} of the listings get a suggestion, right {onTest.Accuracy:0.0%} of the time.") + Environment.NewLine +
            FormattableString.Invariant($"API setting: Ml:Category:MinConfidence = {minConfidence:0.00}") + Environment.NewLine +
            Environment.NewLine +
            FeatureWeights.ToMarkdown(topWords);

        var structured = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["accuracyAtMinConfidence"] = onTest.Accuracy,
            ["coverageAtMinConfidence"] = onTest.Coverage,
            ["ece"] = report.Calibration.ExpectedCalibrationError,
            ["logLoss"] = metrics.LogLoss,
            ["macroAccuracy"] = metrics.MacroAccuracy,
            ["macroF1"] = report.MacroF1,
            ["microAccuracy"] = metrics.MicroAccuracy,
        };

        var settings = new Dictionary<string, double>(StringComparer.Ordinal) { ["minConfidence"] = minConfidence };

        return new TrainingResult(model, text, CategoryPipeline.Algorithm, structured, settings);
    }
}
