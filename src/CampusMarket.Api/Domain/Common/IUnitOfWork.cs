namespace CampusMarket.Api.Domain.Common;

public interface IUnitOfWork
{
    Task<int> CommitAsync(CancellationToken ct);

    /// <summary>
    /// Runs <paramref name="work"/>, which may call <see cref="CommitAsync"/> more than once, so that either all
    /// of its commits are saved or none. Needed when the saves must happen in a given order (moving the active
    /// model version: the old one is deactivated and saved before the new one is activated, because of the
    /// unique index). The default just runs the work, for implementations with nothing to roll back.
    /// </summary>
    Task ExecuteInTransactionAsync(Func<Task> work, CancellationToken ct) => work();
}
