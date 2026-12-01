using System.Text.Json;
using System.Text.Json.Serialization;

namespace CampusMarket.Api.Domain.ModelVersions;

// The feedback of one model in a run: how many examples, how many are new since its last retraining, how many went
// to train and to the holdout, per label, and whether the run trained the model. A model without enough feedback is
// skipped: Trained is false, SkipReason says what is missing and the run creates no version for it.
public sealed record ModelFeedbackCounts(
    int Total,
    int New,
    int Train,
    int Holdout,
    IReadOnlyDictionary<string, int> PerLabel,
    bool Trained,
    string? SkipReason);

// What RetrainingRun.ExampleCounts holds (jsonb), written when the run starts. One place for the JSON shape, so the
// worker that writes it and the query that shows it cannot drift apart.
public sealed record RetrainingExampleCounts(ModelFeedbackCounts Category, ModelFeedbackCounts Spam, int FeedbackWeight)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ModelFeedbackCounts For(MlModel model) => model switch
    {
        MlModel.Category => Category,
        MlModel.Spam => Spam,
        _ => throw new ArgumentOutOfRangeException(nameof(model), model, "Unknown model.")
    };

    // Derived from the counts, so it is not stored.
    [JsonIgnore]
    public IReadOnlyList<MlModel> TrainedModels =>
        Enum.GetValues<MlModel>().Where(m => For(m).Trained).ToList();

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>The counts saved on a run; null when the run has none yet (Queued) or the text is not this shape.</summary>
    public static RetrainingExampleCounts? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonSerializer.Deserialize<RetrainingExampleCounts>(json, Json);
        }
        // Stryker disable once Block : Stryker replaces the block with "return default;", which is the same null
        catch (JsonException)
        {
            return null;
        }
    }
}
