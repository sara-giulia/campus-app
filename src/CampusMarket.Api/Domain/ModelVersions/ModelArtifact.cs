using System.Security.Cryptography;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Domain.ModelVersions;

// The .zip of an Accepted version, in its own table so reading the history never loads the bytes.
// BuiltIn versions use the file shipped in ml-models and Rejected versions are never kept, so only an
// Accepted version gets an artifact, and its content must match the version's ModelSha256.
public sealed class ModelArtifact
{
    public Guid VersionId { get; private set; }
    public byte[] Content { get; private set; } = [];

    private ModelArtifact() { }

    public static Result<ModelArtifact> Create(ModelVersion version, byte[] content)
    {
        if (version.Status != ModelVersionStatus.Accepted)
            return Result<ModelArtifact>.Failure(Error.Validation(
                "ModelArtifact.NotAccepted", "Only an accepted version can have a stored model."));
        if (content.Length == 0)
            return Result<ModelArtifact>.Failure(Error.Validation(
                "ModelArtifact.Empty", "The model content must not be empty."));
        if (!string.Equals(Sha256Of(content), version.ModelSha256, StringComparison.Ordinal))
            return Result<ModelArtifact>.Failure(Error.Validation(
                "ModelArtifact.ShaMismatch", "The model content does not match the SHA-256 of the version."));

        return new ModelArtifact { VersionId = version.Id, Content = content };
    }

    /// <summary>Lower-case hex SHA-256, the format of ModelVersion.ModelSha256.</summary>
    public static string Sha256Of(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}
