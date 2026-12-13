using System.Globalization;
using System.Text;
using CampusMarket.ML.Pipelines;
using Microsoft.ML;

namespace CampusMarket.ML.Training.Evaluation;

public static partial class ExternalEvaluation
{
    // --- Printing ---------------------------------------------------------

    // All twelve test-vs-external cells PrintTable renders, bundled so the
    // caller does not pass a dozen loose arguments.
    internal sealed record EvaluationTable(
        PriceMetrics PriceTest, PriceMetrics PriceExt,
        PriceMetrics PriceBaseTest, PriceMetrics PriceBaseExt,
        MultiMetrics CatTest, MultiMetrics CatExt,
        MultiMetrics CatBaseTest, MultiMetrics CatBaseExt,
        BinMetrics SpamTest, BinMetrics SpamExt,
        BinMetrics SpamBaseTest, BinMetrics SpamBaseExt);

    private static void PrintCounts(List<ListingRow> rows)
    {
        var inv = CultureInfo.InvariantCulture;
        Console.WriteLine();
        Console.WriteLine("=== External evaluation (ml/data/external.csv) ===");
        Console.WriteLine();
        Console.WriteLine(string.Create(inv,
            $"External rows: {rows.Count} total, {rows.Count(r => !r.IsSpam)} non-spam, {rows.Count(r => r.IsSpam)} spam."));

        Console.WriteLine();
        Console.WriteLine("Rows per category:");
        Console.WriteLine("| Category | Non-spam | Spam |");
        Console.WriteLine("|---|---|---|");
        foreach (var cat in Categories)
        {
            var notSpamCount = rows.Count(r => r.Category == cat && !r.IsSpam);
            var spamCount = rows.Count(r => r.Category == cat && r.IsSpam);
            Console.WriteLine(string.Create(inv, $"| {cat} | {notSpamCount} | {spamCount} |"));
        }
    }

    // Price MAE on the external non-spam rows for the two retrained finalists (Current vs Text).
    private static void PrintPriceFeatureSets(MLContext mlContext, PriceTrainer.PriceComparison comparison, List<ListingRow> nonSpamRows)
    {
        var inv = CultureInfo.InvariantCulture;
        var current = RegressionMetrics(PricePredictions(mlContext, comparison.CurrentModel, nonSpamRows));
        var text = RegressionMetrics(PricePredictions(mlContext, comparison.TextModel, nonSpamRows));
        Console.WriteLine();
        Console.WriteLine(string.Create(inv, $"Price on the external set, non-spam ({nonSpamRows.Count} rows), Current vs Text feature set:"));
        Console.WriteLine("| Metric | Current | Text |");
        Console.WriteLine("|---|---|---|");
        Console.WriteLine(string.Create(inv, $"| MAE (lei) | {current.Mae:0.00} | {text.Mae:0.00} |"));
        Console.WriteLine(string.Create(inv, $"| R² | {current.R2:0.000} | {text.R2:0.000} |"));
        Console.WriteLine(string.Create(inv, $"| MAPE | {current.Mape:0.0}% | {text.Mape:0.0}% |"));
        Console.WriteLine(string.Create(inv, $"Saved price model uses the {comparison.Winner} feature set."));
    }

    private static void PrintTable(EvaluationTable d)
    {
        var inv = CultureInfo.InvariantCulture;
        Console.WriteLine();
        Console.WriteLine("Model vs baseline, test part vs external set:");
        Console.WriteLine("| Task | Metric | Test (model) | Test (baseline) | External (model) | External (baseline) |");
        Console.WriteLine("|---|---|---|---|---|---|");
        Console.WriteLine(string.Create(inv, $"| Price (non-spam) | R²   | {d.PriceTest.R2:0.000} | {d.PriceBaseTest.R2:0.000} | {d.PriceExt.R2:0.000} | {d.PriceBaseExt.R2:0.000} |"));
        Console.WriteLine(string.Create(inv, $"| Price (non-spam) | MAE (lei) | {d.PriceTest.Mae:0.00} | {d.PriceBaseTest.Mae:0.00} | {d.PriceExt.Mae:0.00} | {d.PriceBaseExt.Mae:0.00} |"));
        Console.WriteLine(string.Create(inv, $"| Price (non-spam) | MAPE | {d.PriceTest.Mape:0.0}% | {d.PriceBaseTest.Mape:0.0}% | {d.PriceExt.Mape:0.0}% | {d.PriceBaseExt.Mape:0.0}% |"));
        Console.WriteLine(string.Create(inv, $"| Category (non-spam) | Micro accuracy | {d.CatTest.MicroAccuracy:0.000} | {d.CatBaseTest.MicroAccuracy:0.000} | {d.CatExt.MicroAccuracy:0.000} | {d.CatBaseExt.MicroAccuracy:0.000} |"));
        Console.WriteLine(string.Create(inv, $"| Category (non-spam) | Macro accuracy | {d.CatTest.MacroAccuracy:0.000} | {d.CatBaseTest.MacroAccuracy:0.000} | {d.CatExt.MacroAccuracy:0.000} | {d.CatBaseExt.MacroAccuracy:0.000} |"));
        Console.WriteLine(string.Create(inv, $"| Spam (all) | Accuracy  | {d.SpamTest.Accuracy:0.000} | {d.SpamBaseTest.Accuracy:0.000} | {d.SpamExt.Accuracy:0.000} | {d.SpamBaseExt.Accuracy:0.000} |"));
        Console.WriteLine(string.Create(inv, $"| Spam (all) | Precision | {d.SpamTest.Precision:0.000} | {d.SpamBaseTest.Precision:0.000} | {d.SpamExt.Precision:0.000} | {d.SpamBaseExt.Precision:0.000} |"));
        Console.WriteLine(string.Create(inv, $"| Spam (all) | Recall    | {d.SpamTest.Recall:0.000} | {d.SpamBaseTest.Recall:0.000} | {d.SpamExt.Recall:0.000} | {d.SpamBaseExt.Recall:0.000} |"));
        Console.WriteLine(string.Create(inv, $"| Spam (all) | F1 score  | {d.SpamTest.F1:0.000} | {d.SpamBaseTest.F1:0.000} | {d.SpamExt.F1:0.000} | {d.SpamBaseExt.F1:0.000} |"));
        Console.WriteLine();
        Console.WriteLine("Price baseline: mean price of the same Category × Condition on the train part " +
            "(fallbacks: category mean, global mean).");
        Console.WriteLine("Category baseline: most frequent class on the train part.");
        Console.WriteLine("Spam baseline: hand-written rule from Baselines.cs.");
    }

    private static void PrintConfusionMatrix(Dictionary<(string Actual, string Predicted), int> matrix)
    {
        var inv = CultureInfo.InvariantCulture;
        Console.WriteLine();
        Console.WriteLine("Category confusion matrix on external (rows = true, columns = predicted):");
        var header = new StringBuilder("| true \\\\ pred |");
        var sep = new StringBuilder("|---|");
        foreach (var category in Categories)
        {
            header.Append(' ').Append(category).Append(" |");
            sep.Append("---|");
        }
        Console.WriteLine(header.ToString());
        Console.WriteLine(sep.ToString());
        foreach (var trueCat in Categories)
        {
            var sb = new StringBuilder("| ").Append(trueCat).Append(" |");
            foreach (var predCat in Categories)
            {
                var count = matrix.TryGetValue((trueCat, predCat), out var cellCount) ? cellCount : 0;
                sb.Append(' ').Append(count.ToString(inv)).Append(" |");
            }
            Console.WriteLine(sb.ToString());
        }
    }

    private static void PrintTopPriceErrors(List<(ListingRow Row, double Score)> preds)
    {
        var inv = CultureInfo.InvariantCulture;
        Console.WriteLine();
        Console.WriteLine("Top 10 external rows by price error:");
        Console.WriteLine("| Title | Category | True (lei) | Predicted (lei) | Error (lei) |");
        Console.WriteLine("|---|---|---|---|---|");
        var top = preds
            .Select(p => (p.Row, p.Score, Error: Math.Abs(p.Row.Price - p.Score)))
            .OrderByDescending(x => x.Error)
            .Take(10);
        foreach (var x in top)
        {
            Console.WriteLine(string.Create(inv, $"| {Truncate(x.Row.Title, 60)} | {x.Row.Category} | {x.Row.Price:0.00} | {x.Score:0.00} | {x.Error:0.00} |"));
        }
    }

    private static void PrintMisclassifiedSpam(List<(ListingRow Row, bool Predicted)> preds)
    {
        var inv = CultureInfo.InvariantCulture;
        var wrong = preds.Where(p => p.Predicted != p.Row.IsSpam).ToList();
        Console.WriteLine();
        Console.WriteLine(string.Create(inv, $"Misclassified spam rows on external: {wrong.Count}."));
        if (wrong.Count == 0) return;

        Console.WriteLine("| Title | True IsSpam | Predicted IsSpam |");
        Console.WriteLine("|---|---|---|");
        foreach (var wrongPrediction in wrong)
        {
            Console.WriteLine(string.Create(inv, $"| {Truncate(wrongPrediction.Row.Title, 80)} | {wrongPrediction.Row.IsSpam} | {wrongPrediction.Predicted} |"));
        }
    }

    private static string Truncate(string? text, int max)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var clean = text.Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');
        return clean.Length <= max ? clean : clean[..(max - 1)] + "…";
    }
}
