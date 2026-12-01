using System.Globalization;
using CampusMarket.Api.Domain.TrainingExamples;

namespace CampusMarket.Api.Domain.ModelVersions;

// How much feedback a retraining needs before it is worth running (Ml:Retraining). New examples are the ones
// added or relabelled after the data of the last retrained version of the model was read.
public sealed record RetrainingMinimums(int MinNewExamples, int MinSpamPerLabel, int MinCategoryExamples);

// The feedback of one model: all its examples, the new ones, and how many there are per label.
public sealed record ModelExampleCount(
    MlModel Model,
    int Total,
    int New,
    DateTimeOffset? Since,
    IReadOnlyDictionary<string, int> PerLabel);

// Pure rules on the TrainingExamples: which model each example trains, how many are new, and whether a run
// (which always trains both models) has enough of them. Every model must pass its own minimum.
public static class RetrainingEligibility
{
    public static MlModel ModelOf(TrainingExampleKind kind) => kind switch
    {
        TrainingExampleKind.Category => MlModel.Category,
        TrainingExampleKind.Spam => MlModel.Spam,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown example kind.")
    };

    /// <summary>
    /// When the data of the last retrained version (Accepted or Rejected) was read; null when the model was
    /// never retrained (only BuiltIn versions), so every example is new.
    /// </summary>
    public static DateTimeOffset? LastTrainedAt(IEnumerable<ModelVersion> versions) =>
        versions.Where(v => v.RunId is not null).Select(v => (DateTimeOffset?)v.CreatedAt).Max();

    /// <summary>The last change of an example: its relabel, or its creation.</summary>
    public static DateTimeOffset ChangedAt(TrainingExample example) => example.UpdatedAt ?? example.CreatedAt;

    public static ModelExampleCount Count(
        MlModel model, IEnumerable<TrainingExample> examples, DateTimeOffset? lastTrainedAt)
    {
        var mine = examples.Where(e => ModelOf(e.Kind) == model).ToList();
        var perLabel = mine
            .GroupBy(e => e.Label, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var newCount = mine.Count(e => lastTrainedAt is null || ChangedAt(e) > lastTrainedAt.Value);
        return new ModelExampleCount(model, mine.Count, newCount, lastTrainedAt, perLabel);
    }

    /// <summary>
    /// What one model is missing, one line per rule that fails; empty when the model has enough feedback to be
    /// trained. A run trains the models with no problems and skips the others.
    /// </summary>
    public static IReadOnlyList<string> ProblemsOf(ModelExampleCount count, RetrainingMinimums minimums)
    {
        var problems = new List<string>();
        if (count.New < minimums.MinNewExamples)
            problems.Add(Inv($"{count.Model}: {count.New} new examples since the last retraining, at least {minimums.MinNewExamples} needed."));

        switch (count.Model)
        {
            case MlModel.Spam:
                foreach (var label in new[] { TrainingExample.SpamLabel, TrainingExample.NotSpamLabel })
                {
                    var n = count.PerLabel.GetValueOrDefault(label);
                    if (n < minimums.MinSpamPerLabel)
                        problems.Add(Inv($"Spam: {n} '{label}' examples, at least {minimums.MinSpamPerLabel} needed."));
                }
                break;
            case MlModel.Category:
                if (count.Total < minimums.MinCategoryExamples)
                    problems.Add(Inv($"Category: {count.Total} examples, at least {minimums.MinCategoryExamples} needed."));
                break;
        }

        return problems;
    }

    /// <summary>What every model is missing, in model order; used for the 400 when no model can be trained.</summary>
    public static IReadOnlyList<string> Problems(IEnumerable<ModelExampleCount> counts, RetrainingMinimums minimums) =>
        counts.OrderBy(c => c.Model).SelectMany(c => ProblemsOf(c, minimums)).ToList();

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
