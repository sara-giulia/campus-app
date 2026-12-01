using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Moderation;
using CampusMarket.Api.Infrastructure.Observability;
using Microsoft.Extensions.ML;

namespace CampusMarket.Api.Infrastructure.ML;

// Spam when the probability reaches the threshold of the active Spam model version (chosen on validation
// data; Ml:Spam:Threshold for a BuiltIn version), not the model's built-in 0.5, or when one of the SpamRules matches.
public sealed class SpamDetector(
    PredictionEnginePool<SpamInput, SpamPrediction> pool,
    IActiveModels activeModels,
    MetricsRegistry metrics)
    : ISpamDetector
{
    public const string ModelName = "SpamDetection";
    private const string MetricModel = "spam";

    public SpamCheck Check(string title, string? description, decimal price)
    {
        var input = new SpamInput
        {
            Title = title,
            Description = description ?? string.Empty,
            Price = (float)price
        };

        var prediction = metrics.MeasurePrediction(MetricModel, () => pool.Predict(ModelName, input));
        // Read once, so the model decision and the final one use the same value even during a version swap.
        var threshold = activeModels.SpamThreshold;
        var byModel = prediction.Probability >= threshold;

        // A clear rule (link, phone, contact outside the app, money bait) makes it spam even when the
        // model missed it; the probability shown to the admin is then at least SpamRules.RuleProbability.
        var probability = !byModel && SpamRules.Matches(title, description)
            ? Math.Max(prediction.Probability, SpamRules.RuleProbability)
            : prediction.Probability;

        return new SpamCheck(probability >= threshold, Math.Round(probability, 2, MidpointRounding.AwayFromZero));
    }
}
