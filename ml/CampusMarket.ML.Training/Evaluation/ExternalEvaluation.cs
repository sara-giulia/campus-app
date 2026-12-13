using System.Globalization;
using System.Text;
using CampusMarket.ML.Pipelines;
using Microsoft.ML;

namespace CampusMarket.ML.Training.Evaluation;

// External evaluation: loads the three SAVED models (the same .zip files the
// API uses) from ml/models/ and evaluates them on ml/data/external.csv,
// alongside the trivial baselines from Baselines.cs. The same metrics are
// also recomputed on the grouped test part so the final table can show
// test vs external side by side. Nothing here changes the models.
//
// Called from Program.cs after training; no-op when external.csv is missing.
public static partial class ExternalEvaluation
{
    public static void Run(
        MLContext mlContext,
        string externalCsvPath,
        string modelsDir,
        IDataView trainData,
        IDataView testData,
        PriceTrainer.PriceComparison? priceComparison = null)
    {
        if (!File.Exists(externalCsvPath))
        {
            return;
        }

        var externalData = mlContext.Data.LoadFromTextFile<ListingRow>(
            externalCsvPath,
            hasHeader: true,
            separatorChar: ',',
            allowQuoting: true);

        var externalRows = mlContext.Data.CreateEnumerable<ListingRow>(externalData, reuseRowObject: false).ToList();

        var priceModel = mlContext.Model.Load(Path.Combine(modelsDir, "price-regression.zip"), out _);
        var categoryModel = mlContext.Model.Load(Path.Combine(modelsDir, "category-classification.zip"), out _);
        var spamModel = mlContext.Model.Load(Path.Combine(modelsDir, "spam-detection.zip"), out _);

        // Price: non-spam
        var pricePredsExternal = PricePredictions(mlContext, priceModel, externalRows.Where(r => !r.IsSpam).ToList());
        var pricePredsTest = PricePredictions(mlContext, priceModel, NonSpam(mlContext, testData));
        var priceBaselineExternal = PriceBaselinePredictions(mlContext, trainData, externalRows.Where(r => !r.IsSpam).ToList());
        var priceBaselineTest = PriceBaselinePredictions(mlContext, trainData, NonSpam(mlContext, testData));

        var priceMetricsExt = RegressionMetrics(pricePredsExternal);
        var priceMetricsTest = RegressionMetrics(pricePredsTest);
        var priceBaselineMetricsExt = RegressionMetrics(priceBaselineExternal);
        var priceBaselineMetricsTest = RegressionMetrics(priceBaselineTest);

        // Category: non-spam
        var catPredsExternal = CategoryPredictions(mlContext, categoryModel, externalRows.Where(r => !r.IsSpam).ToList());
        var catPredsTest = CategoryPredictions(mlContext, categoryModel, NonSpam(mlContext, testData));
        var catMostFrequent = MostFrequentCategory(mlContext, trainData);
        var catBaselineExternal = externalRows.Where(r => !r.IsSpam).Select(r => (r, Predicted: catMostFrequent)).ToList();
        var catBaselineTest = NonSpam(mlContext, testData).Select(r => (r, Predicted: catMostFrequent)).ToList();

        var catMetricsExt = MulticlassMetrics(catPredsExternal);
        var catMetricsTest = MulticlassMetrics(catPredsTest);
        var catBaselineMetricsExt = MulticlassMetrics(catBaselineExternal);
        var catBaselineMetricsTest = MulticlassMetrics(catBaselineTest);
        var confusionExternal = ConfusionMatrix(catPredsExternal);

        // Spam: all rows
        var spamPredsExternal = SpamPredictions(mlContext, spamModel, externalRows);
        var spamPredsTest = SpamPredictions(mlContext, spamModel, mlContext.Data.CreateEnumerable<ListingRow>(testData, reuseRowObject: false).ToList());
        var spamBaselineExternal = externalRows.Select(r => (r, Predicted: IsSpamByRule(r))).ToList();
        var spamBaselineTest = mlContext.Data.CreateEnumerable<ListingRow>(testData, reuseRowObject: false)
            .Select(r => (r, Predicted: IsSpamByRule(r))).ToList();

        var spamMetricsExt = BinaryMetrics(spamPredsExternal);
        var spamMetricsTest = BinaryMetrics(spamPredsTest);
        var spamBaselineMetricsExt = BinaryMetrics(spamBaselineExternal);
        var spamBaselineMetricsTest = BinaryMetrics(spamBaselineTest);

        PrintCounts(externalRows);
        if (priceComparison is not null)
        {
            PrintPriceFeatureSets(mlContext, priceComparison, externalRows.Where(r => !r.IsSpam).ToList());
        }

        PrintTable(new EvaluationTable(
            priceMetricsTest, priceMetricsExt, priceBaselineMetricsTest, priceBaselineMetricsExt,
            catMetricsTest, catMetricsExt, catBaselineMetricsTest, catBaselineMetricsExt,
            spamMetricsTest, spamMetricsExt, spamBaselineMetricsTest, spamBaselineMetricsExt));
        PrintConfusionMatrix(confusionExternal);
        PrintTopPriceErrors(pricePredsExternal);
        PrintMisclassifiedSpam(spamPredsExternal);
    }

    // --- Prediction helpers -----------------------------------------------

    internal static List<(ListingRow Row, double Score)> PricePredictions(MLContext mlContext, ITransformer model, List<ListingRow> rows)
    {
        if (rows.Count == 0) return new List<(ListingRow, double)>();

        // The Text feature set needs Brand, StorageGb, CpuTier and IsNewOrSealed at Transform time.
        var view = mlContext.Data.LoadFromEnumerable(rows.Select(PriceModelInput.From).ToList());
        var scored = model.Transform(view);
        var scoredRows = mlContext.Data.CreateEnumerable<PriceScored>(scored, reuseRowObject: false).ToList();

        var result = new List<(ListingRow, double)>(rows.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            result.Add((rows[i], Math.Max(0.0, scoredRows[i].Score)));
        }
        return result;
    }

    private static List<(ListingRow Row, string Predicted)> CategoryPredictions(MLContext mlContext, ITransformer model, List<ListingRow> rows)
    {
        if (rows.Count == 0) return new List<(ListingRow, string)>();

        var view = mlContext.Data.LoadFromEnumerable(rows);
        var scored = model.Transform(view);
        var scoredRows = mlContext.Data.CreateEnumerable<CategoryScored>(scored, reuseRowObject: false).ToList();

        var result = new List<(ListingRow, string)>(rows.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            result.Add((rows[i], scoredRows[i].PredictedLabel));
        }
        return result;
    }

    private static List<(ListingRow Row, bool Predicted)> SpamPredictions(MLContext mlContext, ITransformer model, List<ListingRow> rows)
    {
        if (rows.Count == 0) return new List<(ListingRow, bool)>();

        var view = mlContext.Data.LoadFromEnumerable(rows);
        var scored = model.Transform(view);
        var scoredRows = mlContext.Data.CreateEnumerable<SpamScored>(scored, reuseRowObject: false).ToList();

        var result = new List<(ListingRow, bool)>(rows.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            result.Add((rows[i], scoredRows[i].PredictedLabel));
        }
        return result;
    }

    // --- Baselines (matched to Baselines.cs) ------------------------------

    private static List<(ListingRow Row, double Score)> PriceBaselinePredictions(MLContext mlContext, IDataView trainData, List<ListingRow> rows)
    {
        var train = mlContext.Data.CreateEnumerable<ListingRow>(trainData, reuseRowObject: false)
            .Where(r => !r.IsSpam)
            .ToList();

        var catCondMean = train
            .GroupBy(r => (r.Category, r.Condition))
            .ToDictionary(g => g.Key, g => g.Average(r => (double)r.Price));
        var catMean = train
            .GroupBy(r => r.Category)
            .ToDictionary(g => g.Key, g => g.Average(r => (double)r.Price));
        var globalMean = train.Count > 0 ? train.Average(r => (double)r.Price) : 0;

        return rows.Select(r =>
        {
            double prediction;
            if (catCondMean.TryGetValue((r.Category, r.Condition), out var categoryConditionMean)) prediction = categoryConditionMean;
            else if (catMean.TryGetValue(r.Category, out var categoryMean)) prediction = categoryMean;
            else prediction = globalMean;
            return (r, prediction);
        }).ToList();
    }

    private static string MostFrequentCategory(MLContext mlContext, IDataView trainData) =>
        mlContext.Data.CreateEnumerable<ListingRow>(trainData, reuseRowObject: false)
            .Where(r => !r.IsSpam)
            .GroupBy(r => r.Category)
            .OrderByDescending(g => g.Count())
            .First().Key;

    // Spam rule — same patterns as Baselines.cs, so reuse its GeneratedRegex methods
    // instead of declaring duplicates here.
    private static bool IsSpamByRule(ListingRow row)
    {
        var text = (row.Title ?? string.Empty) + " " + (row.Description ?? string.Empty);
        var lower = text.ToLowerInvariant();
        if (Baselines.PhoneRegex().IsMatch(text)) return true;
        if (Baselines.LinkRegex().IsMatch(text)) return true;
        if (lower.Contains("whatsapp") || lower.Contains("telegram")) return true;
        if (Baselines.ExclRegex().IsMatch(text)) return true;
        if (row.Price <= 5f) return true;
        return false;
    }

    private static List<ListingRow> NonSpam(MLContext mlContext, IDataView data) =>
        mlContext.Data.CreateEnumerable<ListingRow>(data, reuseRowObject: false)
            .Where(r => !r.IsSpam)
            .ToList();

    // --- Scored rows ------------------------------------------------------

    private sealed class PriceScored
    {
        public float Price { get; set; }
        public float Score { get; set; }
    }

    private sealed class CategoryScored
    {
        public string Category { get; set; } = string.Empty;
        public string PredictedLabel { get; set; } = string.Empty;
    }

    private sealed class SpamScored
    {
        public bool IsSpam { get; set; }
        public bool PredictedLabel { get; set; }
    }
}
