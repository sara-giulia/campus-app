namespace CampusMarket.Api.Domain.Common;

// Thrown by IUnitOfWork.CommitAsync when the database refused the save because of a unique index that a handler
// must turn into a 409: today only RetrainingRun.OneOpenIndexName (two Admins starting a retraining at the same
// moment). Every other failed save keeps throwing the provider's exception. ConstraintName is the name of the index;
// the original exception is the inner exception.
public sealed class UniqueConstraintException(string? constraintName, Exception innerException)
    : Exception($"A unique constraint was violated ({constraintName ?? "unknown"}).", innerException)
{
    public string? ConstraintName { get; } = constraintName;
}
