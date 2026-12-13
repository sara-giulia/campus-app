using System.Globalization;
using System.Text;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Training.Evaluation;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

public sealed partial class PriceTrainer
{
    private static FeatureSetRun RunFeatureSet(
        MLContext ctx,
        PriceFeatureSet set,
        IReadOnlyList<TrainingRow> trainRows,
        IReadOnlyList<TrainingRow> validationRows,
        IReadOnlyList<TrainingRow> testRows)
    {
        // 1. Six-combination search on train -> validation only.
        var combinations = new (PriceAlgorithm Alg, PriceTarget Tgt)[]
        {
            (PriceAlgorithm.FastTree, PriceTarget.Plain),
            (PriceAlgorithm.FastTree, PriceTarget.Log),
            (PriceAlgorithm.LightGbm, PriceTarget.Plain),
            (PriceAlgorithm.LightGbm, PriceTarget.Log),
            (PriceAlgorithm.Sdca, PriceTarget.Plain),
            (PriceAlgorithm.Sdca, PriceTarget.Log),
        };

        var candidates = new List<Candidate>();
        foreach (var (alg, tgt) in combinations)
        {
            var trainView = BuildView(ctx, trainRows, tgt);
            var validationView = BuildView(ctx, validationRows, tgt);
            var pipeline = BuildPipeline(ctx, alg, tgt, set);
            var model = pipeline.Fit(trainView);
            candidates.Add(new Candidate(set, alg, tgt, EvaluateModel(ctx, model, validationView)));
        }

        var best = candidates
            .OrderBy(r => r.Metrics.Mae)
            .ThenByDescending(r => r.Metrics.R2)
            .First();

        // 2. Retrain the best candidate on train + validation and evaluate once on test.
        var finalPipeline = BuildPipeline(ctx, best.Alg, best.Tgt, set);
        var trainPlusValidation = trainRows.Concat(validationRows).ToList();
        var finalFitView = BuildView(ctx, trainPlusValidation, best.Tgt);
        var finalModel = finalPipeline.Fit(finalFitView);

        var testView = BuildView(ctx, testRows, best.Tgt);
        var testMetrics = EvaluateModelDetailed(ctx, finalModel, testView);
        var baselineMetrics = BaselinePriceDetailed(trainPlusValidation, testRows);

        // 3. Grouped 5-fold CV of the best candidate on train + validation, metrics in lei.
        var crossValidation = GroupedCrossValidation(ctx, trainPlusValidation, best.Alg, best.Tgt, set, folds: 5);

        return new FeatureSetRun(set, candidates, best, finalModel, testMetrics, baselineMetrics, crossValidation);
    }

    private static List<PriceMetrics> GroupedCrossValidation(
        MLContext mlContext,
        IReadOnlyList<TrainingRow> rows,
        PriceAlgorithm algorithm,
        PriceTarget target,
        PriceFeatureSet featureSet,
        int folds)
    {
        var templateIds = rows.Select(r => r.TemplateId).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
        var random = new Random(DatasetSplit.Seed); // NOSONAR: deterministic seeded shuffle for reproducible cross-validation, not security
        for (var i = templateIds.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (templateIds[i], templateIds[j]) = (templateIds[j], templateIds[i]);
        }

        var assignment = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < templateIds.Count; i++)
        {
            assignment[templateIds[i]] = i % folds;
        }

        var results = new List<PriceMetrics>(folds);
        for (var fold = 0; fold < folds; fold++)
        {
            var trainFold = rows.Where(r => assignment[r.TemplateId] != fold).ToList();
            var testFold = rows.Where(r => assignment[r.TemplateId] == fold).ToList();
            if (testFold.Count == 0)
            {
                continue;
            }

            var trainView = BuildView(mlContext, trainFold, target);
            var testView = BuildView(mlContext, testFold, target);
            var pipeline = BuildPipeline(mlContext, algorithm, target, featureSet);
            var model = pipeline.Fit(trainView);
            results.Add(EvaluateModel(mlContext, model, testView));
        }
        return results;
    }

    private sealed record Candidate(PriceFeatureSet Set, PriceAlgorithm Alg, PriceTarget Tgt, PriceMetrics Metrics);

    private sealed record FeatureSetRun(
        PriceFeatureSet Set,
        IReadOnlyList<Candidate> Candidates,
        Candidate Best,
        ITransformer Model,
        PriceMetricsDetailed Test,
        PriceMetricsDetailed Baseline,
        IReadOnlyList<PriceMetrics> Cv);
}
