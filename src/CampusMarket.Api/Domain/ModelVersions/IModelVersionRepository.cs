namespace CampusMarket.Api.Domain.ModelVersions;

public interface IModelVersionRepository
{
    /// <summary>
    /// Adds a version to the current unit of work. Saved by the next CommitAsync.
    /// </summary>
    void Add(ModelVersion version);

    /// <summary>
    /// The version with this id, tracked so an activation is saved by the next CommitAsync; null if there is none.
    /// </summary>
    Task<ModelVersion?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// The active version of the model, tracked; null when the model has none yet.
    /// </summary>
    Task<ModelVersion?> GetActiveAsync(MlModel model, CancellationToken ct = default);

    /// <summary>
    /// A snapshot of every version of the model, newest version first.
    /// </summary>
    Task<IReadOnlyList<ModelVersion>> GetByModelAsync(MlModel model, CancellationToken ct = default);
}
