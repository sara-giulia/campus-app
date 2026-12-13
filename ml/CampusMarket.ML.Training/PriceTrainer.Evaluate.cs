using System.Globalization;
using System.Text;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Training.Evaluation;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

public sealed partial class PriceTrainer
{
    private static PriceMetrics EvaluateModel(MLContext mlContext, ITransformer model, IDataView view)
    {
        var rows = mlContext.Data.CreateEnumerable<ScoredRow>(model.Transform(view), reuseRowObject: false).ToList();
        var actual = rows.Select(r => (double)r.Price).ToArray();
        var predicted = rows.Select(r => Math.Max(0.0, r.Score)).ToArray();
        return Regression(actual, predicted);
    }

    private static PriceMetricsDetailed EvaluateModelDetailed(MLContext mlContext, ITransformer model, IDataView view)
    {
        var rows = mlContext.Data.CreateEnumerable<ScoredRow>(model.Transform(view), reuseRowObject: false).ToList();

        var actual = rows.Select(r => (double)r.Price).ToArray();
        var predicted = rows.Select(r => Math.Max(0.0, r.Score)).ToArray();
        var basic = Regression(actual, predicted);
        var mape = MeanAbsolutePercentageError(actual, predicted);

        var perCategory = rows
            .GroupBy(r => r.Category)
            .ToDictionary(
                g => g.Key,
                g => g.Average(r => Math.Abs((double)r.Price - Math.Max(0.0, r.Score))));

        return new PriceMetricsDetailed(basic.R2, basic.Mae, basic.Rmse, mape, perCategory);
    }

    private static PriceMetricsDetailed BaselinePriceDetailed(IReadOnlyList<TrainingRow> trainRows, IReadOnlyList<TrainingRow> testRows)
    {
        var catCondMean = trainRows
            .GroupBy(r => (r.Category, r.Condition))
            .ToDictionary(g => g.Key, g => g.Average(r => (double)r.Price));

        var catMean = trainRows
            .GroupBy(r => r.Category)
            .ToDictionary(g => g.Key, g => g.Average(r => (double)r.Price));

        var globalMean = trainRows.Average(r => (double)r.Price);

        double Predict(TrainingRow row)
        {
            if (catCondMean.TryGetValue((row.Category, row.Condition), out var categoryConditionMean)) return categoryConditionMean;
            if (catMean.TryGetValue(row.Category, out var categoryMean)) return categoryMean;
            return globalMean;
        }

        var actual = testRows.Select(r => (double)r.Price).ToArray();
        var predicted = testRows.Select(Predict).ToArray();
        var basic = Regression(actual, predicted);
        var mape = MeanAbsolutePercentageError(actual, predicted);

        var perCategory = testRows
            .Select((r, i) => (r.Category, Error: Math.Abs((double)r.Price - predicted[i])))
            .GroupBy(x => x.Category)
            .ToDictionary(g => g.Key, g => g.Average(x => x.Error));

        return new PriceMetricsDetailed(basic.R2, basic.Mae, basic.Rmse, mape, perCategory);
    }

    private static PriceMetrics Regression(double[] actual, double[] predicted)
    {
        var mean = actual.Average();
        double ssTotal = 0;
        double ssRes = 0;
        double sumAbs = 0;
        double sumSq = 0;
        for (var i = 0; i < actual.Length; i++)
        {
            var err = actual[i] - predicted[i];
            ssTotal += (actual[i] - mean) * (actual[i] - mean);
            ssRes += err * err;
            sumAbs += Math.Abs(err);
            sumSq += err * err;
        }
        var r2 = ssTotal > 0 ? 1 - ssRes / ssTotal : 0;
        var mae = sumAbs / actual.Length;
        var rmse = Math.Sqrt(sumSq / actual.Length);
        return new PriceMetrics(r2, mae, rmse);
    }

    private static double MeanAbsolutePercentageError(double[] actual, double[] predicted)
    {
        double sum = 0;
        var count = 0;
        for (var i = 0; i < actual.Length; i++)
        {
            if (actual[i] <= 0) continue;
            sum += Math.Abs(actual[i] - predicted[i]) / actual[i];
            count++;
        }
        return count > 0 ? 100.0 * sum / count : 0;
    }

    private static string FormatMetrics(FeatureSetRun current, FeatureSetRun text, FeatureSetRun winnerRun)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        var winner = winnerRun.Best;

        sb.AppendLine("Validation (non-spam, 12 candidates = 2 feature sets x 3 algorithms x 2 targets, lei):");
        sb.AppendLine("| Features | Algorithm | Target | R² | MAE (lei) | RMSE (lei) |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var candidate in current.Candidates.Concat(text.Candidates))
        {
            var star = candidate == winner ? " **winner**" : string.Empty;
            sb.Append(inv, $"| {FeatureSetLabel(candidate.Set)} | {candidate.Alg} | {TargetLabel(candidate.Tgt)}{star} ");
            sb.Append(inv, $"| {candidate.Metrics.R2:0.000} ");
            sb.Append(inv, $"| {candidate.Metrics.Mae:0.00} ");
            sb.Append(inv, $"| {candidate.Metrics.Rmse:0.00} |");
            sb.AppendLine();
        }

        sb.AppendLine();
        sb.Append(inv, $"Winner: {winner.Alg} / {TargetLabel(winner.Tgt)} / {FeatureSetLabel(winner.Set)} features ");
        sb.Append(inv, $"(validation MAE {winner.Metrics.Mae:0.00} lei, R² {winner.Metrics.R2:0.000})");
        sb.AppendLine();
        sb.AppendLine(winner.Set == PriceFeatureSet.Current
            ? "The Current feature set won: the four explicit text features did not beat today's pipeline on validation, so the saved model does not use them."
            : "The Text feature set won: the explicit text features beat today's pipeline on validation, so the saved model uses them.");

        var cur = current.Best;
        var txt = text.Best;
        var curCv = Summarize(current.Cv);
        var txtCv = Summarize(text.Cv);
        sb.AppendLine();
        sb.AppendLine("Best Current vs best Text (each best candidate retrained on train + validation for test and CV; lei):");
        sb.AppendLine("| Metric | Current | Text |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine(inv, $"| Best candidate | {cur.Alg} / {TargetLabel(cur.Tgt)} | {txt.Alg} / {TargetLabel(txt.Tgt)} |");
        sb.AppendLine(inv, $"| Validation MAE | {cur.Metrics.Mae:0.00} lei | {txt.Metrics.Mae:0.00} lei |");
        sb.AppendLine(inv, $"| Validation R² | {cur.Metrics.R2:0.000} | {txt.Metrics.R2:0.000} |");
        sb.AppendLine(inv, $"| Test MAE | {current.Test.Mae:0.00} lei | {text.Test.Mae:0.00} lei |");
        sb.AppendLine(inv, $"| Test R² | {current.Test.R2:0.000} | {text.Test.R2:0.000} |");
        sb.AppendLine(inv, $"| Test RMSE | {current.Test.Rmse:0.00} lei | {text.Test.Rmse:0.00} lei |");
        sb.AppendLine(inv, $"| Test MAPE | {current.Test.Mape:0.0}% | {text.Test.Mape:0.0}% |");
        sb.AppendLine(inv, $"| 5-fold CV MAE | {curCv.Mae.Mean:0.00} ± {curCv.Mae.StdDev:0.00} lei | {txtCv.Mae.Mean:0.00} ± {txtCv.Mae.StdDev:0.00} lei |");
        sb.AppendLine(inv, $"| 5-fold CV R² | {curCv.R2.Mean:0.000} ± {curCv.R2.StdDev:0.000} | {txtCv.R2.Mean:0.000} ± {txtCv.R2.StdDev:0.000} |");
        sb.AppendLine(inv, $"| 5-fold CV RMSE | {curCv.Rmse.Mean:0.00} ± {curCv.Rmse.StdDev:0.00} lei | {txtCv.Rmse.Mean:0.00} ± {txtCv.Rmse.StdDev:0.00} lei |");

        var test = winnerRun.Test;
        var baseline = winnerRun.Baseline;
        sb.AppendLine();
        sb.AppendLine(inv, $"Test (non-spam, saved winner [{FeatureSetLabel(winner.Set)}] vs mean-by-Category-x-Condition baseline, lei):");
        sb.AppendLine("| Metric | Winner | Baseline |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine(inv, $"| R²   | {test.R2:0.000} | {baseline.R2:0.000} |");
        sb.AppendLine(inv, $"| MAE  | {test.Mae:0.00} lei | {baseline.Mae:0.00} lei |");
        sb.AppendLine(inv, $"| RMSE | {test.Rmse:0.00} lei | {baseline.Rmse:0.00} lei |");
        sb.AppendLine(inv, $"| MAPE | {test.Mape:0.0}% | {baseline.Mape:0.0}% |");

        sb.AppendLine();
        sb.AppendLine("MAE per category on test (lei):");
        sb.AppendLine("| Category | Winner | Baseline |");
        sb.AppendLine("|---|---|---|");
        var categories = test.MaePerCategory.Keys
            .Union(baseline.MaePerCategory.Keys)
            .OrderBy(c => c, StringComparer.Ordinal);
        foreach (var cat in categories)
        {
            var winnerMae = test.MaePerCategory.TryGetValue(cat, out var winnerMaeValue) ? winnerMaeValue.ToString("0.00", inv) + " lei" : "–";
            var baselineMae = baseline.MaePerCategory.TryGetValue(cat, out var baselineMaeValue) ? baselineMaeValue.ToString("0.00", inv) + " lei" : "–";
            sb.AppendLine(inv, $"| {cat} | {winnerMae} | {baselineMae} |");
        }

        var winnerCv = winnerRun.Set == PriceFeatureSet.Current ? curCv : txtCv;
        sb.AppendLine();
        sb.AppendLine("5-fold grouped CV of the winner on train + validation (by TemplateId, non-spam):");
        sb.AppendLine(inv, $"  R²:   {winnerCv.R2.Mean:0.000} ± {winnerCv.R2.StdDev:0.000}");
        sb.AppendLine(inv, $"  MAE:  {winnerCv.Mae.Mean:0.00} ± {winnerCv.Mae.StdDev:0.00} lei");
        sb.AppendLine(inv, $"  RMSE: {winnerCv.Rmse.Mean:0.00} ± {winnerCv.Rmse.StdDev:0.00} lei");

        if (test.Mae >= baseline.Mae)
        {
            sb.AppendLine();
            sb.AppendLine("WARNING: the winner does not beat the baseline on MAE. Stop and investigate before shipping this model (see docs/ml/price.md).");
        }

        return sb.ToString().TrimEnd();
    }

    private static CvSummary Summarize(IReadOnlyList<PriceMetrics> foldMetrics) =>
        new(Stats(foldMetrics.Select(m => m.R2)), Stats(foldMetrics.Select(m => m.Mae)), Stats(foldMetrics.Select(m => m.Rmse)));

    private static (double Mean, double StdDev) Stats(IEnumerable<double> values)
    {
        var arr = values.ToArray();
        if (arr.Length == 0) return (0, 0);
        var mean = arr.Average();
        var variance = arr.Sum(v => (v - mean) * (v - mean)) / arr.Length;
        return (mean, Math.Sqrt(variance));
    }

    private static string TargetLabel(PriceTarget target) => target == PriceTarget.Log ? "log1p(Price)" : "Price";

    private static string FeatureSetLabel(PriceFeatureSet set) => set == PriceFeatureSet.Text ? "Text" : "Current";

    public sealed record PriceMetrics(double R2, double Mae, double Rmse);

    public sealed record PriceMetricsDetailed(double R2, double Mae, double Rmse, double Mape, IReadOnlyDictionary<string, double> MaePerCategory);

    // The two retrained finalists, so the external evaluation can score both on external.csv.
    public sealed record PriceComparison(ITransformer CurrentModel, ITransformer TextModel, PriceFeatureSet Winner);

    private sealed record CvSummary((double Mean, double StdDev) R2, (double Mean, double StdDev) Mae, (double Mean, double StdDev) Rmse);
}
