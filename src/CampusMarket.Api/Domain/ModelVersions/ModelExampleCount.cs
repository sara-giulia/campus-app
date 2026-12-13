namespace CampusMarket.Api.Domain.ModelVersions;

// The feedback of one model: all its examples, the new ones, and how many there are per label.
public sealed record ModelExampleCount(
    MlModel Model,
    int Total,
    int New,
    DateTimeOffset? Since,
    IReadOnlyDictionary<string, int> PerLabel);
