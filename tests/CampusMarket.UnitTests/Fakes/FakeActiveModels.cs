using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Fakes;

// Stands in for ActiveModelRegistry: the thresholds and the loaded versions are set by the test.
// LoadAsync records the version, calls OnLoad (so a test can look at the state at that moment),
// then throws LoadException when it is set, otherwise swaps the loaded version of the model.
public sealed class FakeActiveModels : IActiveModels
{
    public double CategoryMinConfidence { get; set; } = 0.6;

    public double SpamThreshold { get; set; } = 0.5;

    public Dictionary<MlModel, Guid> Loaded { get; } = new();

    public HashSet<Guid> UnavailableIds { get; } = new();

    public List<ModelVersion> LoadedVersions { get; } = new();

    public Action<ModelVersion>? OnLoad { get; set; }

    public Exception? LoadException { get; set; }

    public int IsAvailableCount { get; private set; }

    public Guid? ActiveVersionId(MlModel model) => Loaded.TryGetValue(model, out var id) ? id : null;

    public bool IsAvailable(ModelVersion version)
    {
        IsAvailableCount++;
        return !UnavailableIds.Contains(version.Id);
    }

    public Task LoadAsync(ModelVersion version, CancellationToken ct)
    {
        LoadedVersions.Add(version);
        OnLoad?.Invoke(version);
        if (LoadException is not null)
            throw LoadException;

        Loaded[version.Model] = version.Id;
        return Task.CompletedTask;
    }
}
