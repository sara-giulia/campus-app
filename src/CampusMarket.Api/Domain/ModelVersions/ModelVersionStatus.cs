namespace CampusMarket.Api.Domain.ModelVersions;

// BuiltIn: the model file shipped with the API (ml/models), registered at startup; it has no artifact in the database.
// Accepted: a retrained model that passed the quality gate; its .zip is in ModelArtifacts and it can be activated.
// Rejected: a retrained model that failed the quality gate; only its metrics and reasons are kept, never an artifact.
// Stored by name (string).
public enum ModelVersionStatus
{
    BuiltIn,
    Accepted,
    Rejected
}
