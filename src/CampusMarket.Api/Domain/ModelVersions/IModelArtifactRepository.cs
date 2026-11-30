namespace CampusMarket.Api.Domain.ModelVersions;

// Where the .zip of the Accepted versions is kept (PostgreSQL bytea today; a private bucket could replace it).
public interface IModelArtifactRepository
{
    /// <summary>
    /// Adds an artifact to the current unit of work. Saved by the next CommitAsync.
    /// </summary>
    void Add(ModelArtifact artifact);

    /// <summary>
    /// The model bytes of the version; null when it has no artifact (BuiltIn or Rejected).
    /// </summary>
    Task<byte[]?> GetContentAsync(Guid versionId, CancellationToken ct = default);
}
