namespace CampusMarket.Api.Domain.ModelVersions;

public interface IRetrainingRunRepository
{
    /// <summary>
    /// Adds a run to the current unit of work. Saved by the next CommitAsync; a second open run (Queued or
    /// Running) is refused by the database with <see cref="Common.UniqueConstraintException"/>
    /// (constraint <see cref="RetrainingRun.OneOpenIndexName"/>).
    /// </summary>
    void Add(RetrainingRun run);

    /// <summary>
    /// The run with this id, tracked so a change is saved by the next CommitAsync; null if there is none.
    /// </summary>
    Task<RetrainingRun?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// The run that is Queued or Running, tracked; null when there is none (there is at most one).
    /// </summary>
    Task<RetrainingRun?> GetOpenAsync(CancellationToken ct = default);

    /// <summary>
    /// One page of the runs, newest request first (then by Id), and how many runs there are in total.
    /// <paramref name="page"/> starts at 1.
    /// </summary>
    Task<(IReadOnlyList<RetrainingRun> Items, int TotalCount)> GetPageAsync(
        int page, int pageSize, CancellationToken ct = default);
}
