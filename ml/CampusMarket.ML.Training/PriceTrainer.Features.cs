using System.Globalization;
using System.Text;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.ML.Pipelines;
using CampusMarket.ML.Training.Evaluation;
using Microsoft.ML;

namespace CampusMarket.ML.Training;

public sealed partial class PriceTrainer
{
    public static IEstimator<ITransformer> BuildPipeline(
        MLContext mlContext,
        PriceAlgorithm algorithm,
        PriceTarget target,
        PriceFeatureSet featureSet = PriceFeatureSet.Current)
    {
        IEstimator<ITransformer> pipeline =
            mlContext.Transforms.Categorical.OneHotEncoding("CategoryEncoded", nameof(TrainingRow.Category))
                .Append(mlContext.Transforms.Categorical.OneHotEncoding("ConditionEncoded", nameof(TrainingRow.Condition)))
                .Append(mlContext.Transforms.Text.FeaturizeText("TitleFeatures", nameof(TrainingRow.Title)))
                .Append(mlContext.Transforms.Text.FeaturizeText("DescriptionFeatures", nameof(TrainingRow.Description)));

        if (featureSet == PriceFeatureSet.Text)
        {
            pipeline = pipeline
                .Append(mlContext.Transforms.Categorical.OneHotEncoding("BrandEncoded", nameof(TrainingRow.Brand)))
                .Append(mlContext.Transforms.Concatenate("Features",
                    "CategoryEncoded", "ConditionEncoded", "TitleFeatures", "DescriptionFeatures",
                    "BrandEncoded", nameof(TrainingRow.StorageGb), nameof(TrainingRow.CpuTier), nameof(TrainingRow.IsNewOrSealed)));
        }
        else
        {
            pipeline = pipeline.Append(mlContext.Transforms.Concatenate("Features",
                "CategoryEncoded", "ConditionEncoded", "TitleFeatures", "DescriptionFeatures"));
        }

        pipeline = algorithm switch
        {
            PriceAlgorithm.FastTree => pipeline.Append(
                mlContext.Regression.Trainers.FastTree(new Microsoft.ML.Trainers.FastTree.FastTreeRegressionTrainer.Options
                {
                    LabelColumnName = "Label",
                    FeatureColumnName = "Features",
                    NumberOfThreads = 1,
                })),
            PriceAlgorithm.LightGbm => pipeline.Append(
                mlContext.Regression.Trainers.LightGbm(new Microsoft.ML.Trainers.LightGbm.LightGbmRegressionTrainer.Options
                {
                    LabelColumnName = "Label",
                    FeatureColumnName = "Features",
                    NumberOfThreads = 1,
                })),
            PriceAlgorithm.Sdca => pipeline.Append(
                mlContext.Regression.Trainers.Sdca(new Microsoft.ML.Trainers.SdcaRegressionTrainer.Options
                {
                    LabelColumnName = "Label",
                    FeatureColumnName = "Features",
                    NumberOfThreads = 1,
                })),
            _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, "Unknown price algorithm."),
        };

        if (target == PriceTarget.Log)
        {
            // Rename the regressor's Score (log space) to ScoreLog, then rewrite
            // Score = exp(ScoreLog) - 1 so the saved model's Score is in lei.
            pipeline = pipeline
                .Append(mlContext.Transforms.CopyColumns("ScoreLog", "Score"))
                .Append(mlContext.Transforms.Expression("Score", "x : exp(x) - 1", "ScoreLog"));
        }

        return pipeline;
    }
}
