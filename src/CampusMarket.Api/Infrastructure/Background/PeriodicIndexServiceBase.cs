namespace CampusMarket.Api.Infrastructure.Background;

// Shared shell for the search-by-photo indexing services: at start it checks that the embedder is wired
// up (otherwise it logs off and stops), then runs one pass and one every Period while the app is alive.
// The derived class only says which embedder to look for, which indexer to run and what to log; the loop,
// the scope and the exception handling live here.
public abstract class PeriodicIndexServiceBase<TIndexer>(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory)
    : BackgroundService
    where TIndexer : notnull
{
    // Tests shorten it so the periodic tick fires within the test timeout.
    internal static TimeSpan Period { get; set; } = TimeSpan.FromMinutes(1);

    protected abstract bool IsEmbedderReady(IServiceProvider services);
    protected abstract Task<int> RunIndexerAsync(TIndexer indexer, CancellationToken ct);
    protected abstract void OnOff();
    protected abstract void OnIndexed(int count);
    protected abstract void OnFailed(Exception exception);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!IsEmbedderReady(services))
        {
            OnOff();
            return Task.CompletedTask;
        }
        return PeriodicIndexing.RunAsync(Period, IndexAsync, stoppingToken);
    }

    private Task IndexAsync(CancellationToken ct) =>
        PeriodicIndexing.IndexInScopeAsync<TIndexer>(
            scopeFactory,
            RunIndexerAsync,
            OnIndexed,
            OnFailed,
            ct);
}
