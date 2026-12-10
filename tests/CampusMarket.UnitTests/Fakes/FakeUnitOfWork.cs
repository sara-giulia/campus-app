using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public int TransactionCount { get; private set; }

    // When set, CommitAsync throws it and does not count the save (the database refused it).
    public Exception? CommitException { get; set; }

    // Called at each successful commit, before it is counted: a test reads the state the commit saves.
    public Action? OnCommit { get; set; }

    public Task<int> CommitAsync(CancellationToken ct)
    {
        if (CommitException is not null)
            throw CommitException;
        OnCommit?.Invoke();
        SaveCount++;
        return Task.FromResult(0);
    }

    // Nothing to roll back in memory: it only counts the transactions and runs the work, like the default.
    public Task ExecuteInTransactionAsync(Func<Task> work, CancellationToken ct)
    {
        TransactionCount++;
        return work();
    }
}
