using System.Globalization;
using CampusMarket.ML.Pipelines;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

// Loads ml/data/messages.csv, trains the message spam model on its own MLContext (so the four listing
// models do not change), saves it with its .json, and scores the hand-written messages of
// ml/data/messages-external.csv.
public static class MessageSpamTraining
{
    public static void Run(string mlDir, string modelsDir)
    {
        var csvPath = Path.Combine(mlDir, "data", "messages.csv");
        var mlContext = new MLContext(seed: DatasetSplit.Seed);
        var data = Load(mlContext, csvPath);
        var rows = mlContext.Data.CreateEnumerable<MessageRow>(data, reuseRowObject: false).ToList();
        var split = MessageSplit.Of(rows);
        var testCount = rows.Count(split.IsTest);
        var trainCount = rows.Count - testCount;

        Console.WriteLine();
        Console.WriteLine($"=== {MessageSpamTrainer.Name} ===");
        Console.WriteLine($"Messages: training {trainCount} ({rows.Where(r => !split.IsTest(r)).Select(r => r.TemplateId).Distinct().Count()} templates), " +
                          $"test {testCount} ({rows.Where(split.IsTest).Select(r => r.TemplateId).Distinct().Count()} templates)");

        var result = MessageSpamTrainer.Train(mlContext, data, split);
        Console.WriteLine(result.MetricsText);

        var modelPath = Path.Combine(modelsDir, MessageSpamTrainer.ModelFileName);
        mlContext.Model.Save(result.Model, data.Schema, modelPath);
        ModelMetadata.Save(new ModelMetadata.Input(
            ModelFilePath: modelPath,
            ModelName: MessageSpamTrainer.Name,
            Algorithm: result.Algorithm,
            TestMetrics: result.TestMetrics,
            CsvPath: csvPath,
            Rows: new ModelMetadata.DatasetCounts(trainCount, Validation: 0, testCount),
            Settings: result.Settings,
            Split: MessageSplit.Description));
        Console.WriteLine($"Saved model to {modelPath}");

        var externalPath = Path.Combine(mlDir, "data", "messages-external.csv");
        if (File.Exists(externalPath))
            PrintExternal(mlContext, result.Model, externalPath, result.Settings!);
    }

    public static IDataView Load(MLContext mlContext, string path) =>
        mlContext.Data.LoadFromTextFile<MessageRow>(path, hasHeader: true, separatorChar: ',', allowQuoting: true);

    private static void PrintExternal(MLContext mlContext, ITransformer model, string path, IReadOnlyDictionary<string, double> settings)
    {
        var rows = mlContext.Data.CreateEnumerable<MessageRow>(Load(mlContext, path), reuseRowObject: false).ToList();
        var engine = mlContext.Model.CreatePredictionEngine<MessageRow, Scored>(model);
        var predictions = rows.Select(r => new ClassificationReport.BinaryPrediction(r.IsSpam, engine.Predict(r).Probability)).ToList();
        var warning = ClassificationReport.Binary(predictions, settings["threshold"]);
        var block = ClassificationReport.Binary(predictions, settings["blockThreshold"]);

        Console.WriteLine();
        Console.WriteLine($"Hand-written messages ({rows.Count}, {rows.Count(r => r.IsSpam)} spam), the model alone:");
        Console.WriteLine(FormattableString.Invariant($"  warning at {settings["threshold"]:0.00}: precision {warning.Precision:0.000}, recall {warning.Recall:0.000}, F1 {warning.F1:0.000} (FP {warning.FalsePositives}, FN {warning.FalseNegatives})"));
        Console.WriteLine(FormattableString.Invariant($"  block at {settings["blockThreshold"]:0.00}: recall {block.Recall:0.000}, normal messages blocked {block.FalsePositives}"));
        foreach (var (row, p) in rows.Zip(predictions).Where(x => (x.Second.Probability >= settings["threshold"]) != x.First.IsSpam))
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  mistake: {p.Probability:0.00} spam={row.IsSpam}  {row.Text}"));
    }

    private sealed class Scored
    {
        public float Probability { get; set; }
    }
}
