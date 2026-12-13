using System.Globalization;
using System.Text;
using CampusMarket.ML.Pipelines;
using Microsoft.ML;

namespace CampusMarket.ML.Training.Evaluation;

public static partial class ExternalEvaluation
{
    // --- Metrics ----------------------------------------------------------

    public sealed record PriceMetrics(double R2, double Mae, double Mape);
    public sealed record MultiMetrics(double MicroAccuracy, double MacroAccuracy);
    public sealed record BinMetrics(double Accuracy, double Precision, double Recall, double F1);

    internal static PriceMetrics RegressionMetrics(List<(ListingRow Row, double Score)> preds)
    {
        if (preds.Count == 0) return new PriceMetrics(0, 0, 0);
        var actual = preds.Select(p => (double)p.Row.Price).ToArray();
        var predicted = preds.Select(p => p.Score).ToArray();

        var mean = actual.Average();
        double ssTotal = 0, ssRes = 0, sumAbs = 0, mapeSum = 0;
        var mapeCount = 0;
        for (var i = 0; i < actual.Length; i++)
        {
            var err = actual[i] - predicted[i];
            ssTotal += (actual[i] - mean) * (actual[i] - mean);
            ssRes += err * err;
            sumAbs += Math.Abs(err);
            if (actual[i] > 0)
            {
                mapeSum += Math.Abs(err) / actual[i];
                mapeCount++;
            }
        }
        var r2 = ssTotal > 0 ? 1 - ssRes / ssTotal : 0;
        var mae = sumAbs / actual.Length;
        var mape = mapeCount > 0 ? 100.0 * mapeSum / mapeCount : 0;
        return new PriceMetrics(r2, mae, mape);
    }

    private static MultiMetrics MulticlassMetrics(List<(ListingRow Row, string Predicted)> preds)
    {
        if (preds.Count == 0) return new MultiMetrics(0, 0);
        var correct = preds.Count(p => p.Row.Category == p.Predicted);
        var micro = (double)correct / preds.Count;

        var classes = preds.Select(p => p.Row.Category).Distinct().ToList();
        double macroSum = 0;
        var seen = 0;
        foreach (var label in classes)
        {
            var total = preds.Count(p => p.Row.Category == label);
            var good = preds.Count(p => p.Row.Category == label && p.Predicted == label);
            if (total > 0)
            {
                macroSum += (double)good / total;
                seen++;
            }
        }
        var macro = seen > 0 ? macroSum / seen : 0;
        return new MultiMetrics(micro, macro);
    }

    private static BinMetrics BinaryMetrics(List<(ListingRow Row, bool Predicted)> preds)
    {
        if (preds.Count == 0) return new BinMetrics(0, 0, 0, 0);
        var tp = 0; var fp = 0; var tn = 0; var fn = 0;
        foreach (var prediction in preds)
        {
            if (prediction.Predicted && prediction.Row.IsSpam) tp++;
            else if (prediction.Predicted && !prediction.Row.IsSpam) fp++;
            else if (!prediction.Predicted && prediction.Row.IsSpam) fn++;
            else tn++;
        }
        var accuracy = (double)(tp + tn) / preds.Count;
        var precision = tp + fp > 0 ? (double)tp / (tp + fp) : 0;
        var recall = tp + fn > 0 ? (double)tp / (tp + fn) : 0;
        var f1 = precision + recall > 0 ? 2 * precision * recall / (precision + recall) : 0;
        return new BinMetrics(accuracy, precision, recall, f1);
    }

    private static readonly string[] Categories =
    {
        "Electronics", "LabEquipment", "Notes", "Other", "Textbook",
    };

    private static Dictionary<(string Actual, string Predicted), int> ConfusionMatrix(List<(ListingRow Row, string Predicted)> preds)
    {
        var confusion = new Dictionary<(string, string), int>();
        foreach (var prediction in preds)
        {
            var key = (prediction.Row.Category, prediction.Predicted);
            confusion[key] = confusion.TryGetValue(key, out var count) ? count + 1 : 1;
        }
        return confusion;
    }
}
