namespace CampusMarket.Api.Domain.ModelVersions;

// Stored by name (string).
public enum RetrainingRunStatus
{
    Queued,
    Running,
    Succeeded,
    Failed,
    Interrupted
}
