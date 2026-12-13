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
