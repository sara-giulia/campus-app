using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeModelVersionRepository : IModelVersionRepository
{
    public List<ModelVersion> Items { get; } = new();

    public int GetByIdCount { get; private set; }

    public void Add(ModelVersion version) => Items.Add(version);

    public Task<ModelVersion?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        GetByIdCount++;
        return Task.FromResult(Items.FirstOrDefault(v => v.Id == id));
    }

    public Task<ModelVersion?> GetActiveAsync(MlModel model, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(v => v.Model == model && v.IsActive));

    public Task<IReadOnlyList<ModelVersion>> GetByModelAsync(MlModel model, CancellationToken ct = default)
    {
        IReadOnlyList<ModelVersion> snapshot = Items
            .Where(v => v.Model == model)
            .OrderByDescending(v => v.Version)
            .ToList();
        return Task.FromResult(snapshot);
    }
}
