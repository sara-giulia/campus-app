using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.Api.Infrastructure.ML.Versions;

// The .zip of a version, checked against its SHA-256: the shipped file for a BuiltIn version, the stored artifact
// for an Accepted one. Used by ActiveModelRegistry (to load the active model) and by the retraining (to measure
// the active model next to the candidate).
public static class ModelBytes
{
    /// <summary>
    /// The model bytes of <paramref name="version"/>. <paramref name="artifacts"/> is only asked for an Accepted
    /// version. Throws when the bytes are missing or do not match the SHA-256 of the version, and for a Rejected one.
    /// </summary>
    public static async Task<byte[]> ReadAsync(
        ModelVersion version, MlOptions options, Func<IModelArtifactRepository> artifacts, CancellationToken ct)
    {
        switch (version.Status)
        {
            case ModelVersionStatus.BuiltIn:
            {
                // A BuiltIn version is the shipped file with that SHA; after a deploy with another file the old
                // BuiltIn version can no longer be loaded (its bytes are gone).
                var path = ShippedModels.PathOf(options, version.Model);
                if (!File.Exists(path))
                    throw new InvalidOperationException($"The shipped model file {ShippedModels.FileName(version.Model)} is missing.");
                var bytes = await File.ReadAllBytesAsync(path, ct);
                if (!string.Equals(ModelArtifact.Sha256Of(bytes), version.ModelSha256, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        $"The shipped model file of {version.Model} is not the one of v{version.Version} any more (SHA-256 differs).");
                return bytes;
            }
            case ModelVersionStatus.Accepted:
            {
                var bytes = await artifacts().GetContentAsync(version.Id, ct)
                            ?? throw new InvalidOperationException($"v{version.Version} of {version.Model} has no stored model.");
                if (!string.Equals(ModelArtifact.Sha256Of(bytes), version.ModelSha256, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        $"The stored model of v{version.Version} of {version.Model} does not match its SHA-256.");
                return bytes;
            }
            default:
                throw new InvalidOperationException("A rejected version has no model to load.");
        }
    }
}
