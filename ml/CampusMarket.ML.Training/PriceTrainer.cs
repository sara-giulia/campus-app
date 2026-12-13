using System.Globalization;
using System.Text;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Training.Evaluation;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

// Price regression trainer (price v2). Trains on non-spam rows only; spam
// prices are absurd on purpose and would bias the model.
//
// Two feature sets:
//   - Current: Category and Condition one-hot encoded, Title and Description
//     featurized as text. Exactly the pipeline of the first price v2.
//   - Text: Current plus four explicit features read from title + description by
//     PriceTextFeatures (the same file the API uses): OneHot(Brand), StorageGb,
//     CpuTier, IsNewOrSealed.
//
// Model selection: twelve candidates (two feature sets x three algorithms x two
// targets) are trained on the train part and scored on the validation part; the
// test part is held out. Winner by MAE in lei, tie-break by R². Each feature set's
// best candidate is retrained on train + validation, evaluated once on the test
// part and cross-validated (5-fold grouped); the metrics text compares the two.
// The overall winner is the saved model, whichever feature set it comes from.
//
// Seeds: every component created on an MLContext draws a seed from it, and the
// price trainer runs first, so extra work on the shared context would change the
// category, spam and similar models trained after it. The Current feature set
// therefore runs on the shared context with exactly the calls it always made, and
// everything Text-related runs on a private MLContext(seed: DatasetSplit.Seed).
//
// Target choice: when Target.Log is picked the regressor learns log1p(Price)
// and its raw Score is in log space. The pipeline then appends an Expression
// transform that undoes the log (Score = exp(ScoreLog) - 1), so the saved
// model always exposes a Score column in lei. The API's PriceSuggester can
// keep reading Score without knowing which target won; the Expression
// transform is a built-in ML.NET transform and needs no custom registration
// on the load side.
//
// Metrics (R², MAE, RMSE, MAPE %, MAE per category) are always computed in
// lei: the pipeline's Score column already is, whatever the target. On top of
// the single hold-out, the trainer runs a 5-fold grouped cross-validation on
// train + validation (grouped by TemplateId, same non-spam filter) and reports
// R², MAE and RMSE as mean ± std.
public sealed partial class PriceTrainer : IModelTrainer
{
    public string Name => "Price regression (model selection on validation)";

    public string ModelFileName => "price-regression.zip";

    // Both retrained finalists of the last Train call, for the external evaluation.
    public PriceComparison? Comparison { get; private set; }

    public TrainingResult Train(MLContext mlContext, IDataView trainData, IDataView validationData, IDataView testData)
    {
        var trainRows = NonSpamRows(mlContext, trainData);
        var validationRows = NonSpamRows(mlContext, validationData);
        var testRows = NonSpamRows(mlContext, testData);

        // Current runs on the shared context, Text on a private one (see the header).
        var current = RunFeatureSet(mlContext, PriceFeatureSet.Current, trainRows, validationRows, testRows);
        var text = RunFeatureSet(new MLContext(seed: DatasetSplit.Seed), PriceFeatureSet.Text, trainRows, validationRows, testRows);

        // Same winner rule over all twelve candidates: MAE on validation, then R².
        var winnerRun = new[] { current, text }
            .OrderBy(r => r.Best.Metrics.Mae)
            .ThenByDescending(r => r.Best.Metrics.R2)
            .First();

        Comparison = new PriceComparison(current.Model, text.Model, winnerRun.Set);

        var text12 = FormatMetrics(current, text, winnerRun);
        var winner = winnerRun.Best;
        var algorithm = $"{winner.Alg} / {TargetLabel(winner.Tgt)} / {FeatureSetLabel(winner.Set)} features";
        var structured = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["mae"] = winnerRun.Test.Mae,
            ["mape"] = winnerRun.Test.Mape,
            ["r2"] = winnerRun.Test.R2,
            ["rmse"] = winnerRun.Test.Rmse,
        };
        return new TrainingResult(winnerRun.Model, text12, algorithm, structured);
    }
}

// What a price model scores: the four columns of a listing plus the four text features.
// Used wherever a saved price model is scored from ListingRow data (baselines, external set),
// because a model trained on the Text feature set needs the extra columns at Transform time.
public sealed class PriceModelInput
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Condition { get; set; } = string.Empty;

    public float Price { get; set; }

    public string Brand { get; set; } = PriceTextFeatures.NoBrand;

    public float StorageGb { get; set; }

    public float CpuTier { get; set; }

    public float IsNewOrSealed { get; set; }

    public static PriceModelInput From(ListingRow row)
    {
        var features = PriceTextFeatures.Extract(row.Title, row.Description);
        return new PriceModelInput
        {
            Title = row.Title,
            Description = row.Description,
            Category = row.Category,
            Condition = row.Condition,
            Price = row.Price,
            Brand = features.Brand,
            StorageGb = features.StorageGb,
            CpuTier = features.CpuTier,
            IsNewOrSealed = features.IsNewOrSealed,
        };
    }
}

public enum PriceAlgorithm
{
    FastTree,
    LightGbm,
    Sdca,
}

public enum PriceTarget
{
    Plain,
    Log,
}

public enum PriceFeatureSet
{
    Current,
    Text,
}
