namespace CampusMarket.Api.Infrastructure.Background;

// Shared loop for the search-by-photo indexing services: one pass at start, then one every period while the
// app is alive, leaving only when the stopping token is cancelled. The background services are small and
// differ only in which indexer they ask for and which log lines they write, so keep that in them and let
// the loop live here.
internal static class PeriodicIndexing
{
    // Runs indexOnce at start and then once every period, until stoppingToken is cancelled.
    public static async Task RunAsync(
        TimeSpan period,
        Func<CancellationToken, Task> indexOnce,
        CancellationToken stoppingToken)
    {
        try
        {
            await indexOnce(stoppingToken);
            using var timer = new PeriodicTimer(period);
            while (true)
            {
                await timer.WaitForNextTickAsync(stoppingToken);
                await indexOnce(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    // Opens a scope, resolves the indexer, runs it and reports what happened through the given callbacks.
    public static async Task IndexInScopeAsync<TIndexer>(
        IServiceScopeFactory scopeFactory,
        Func<TIndexer, CancellationToken, Task<int>> indexPending,
        Action<int> logIndexed,
        Action<Exception> logFailed,
        CancellationToken ct)
        where TIndexer : notnull
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var indexer = scope.ServiceProvider.GetRequiredService<TIndexer>();
            var indexed = await indexPending(indexer, ct);
            if (indexed > 0)
                logIndexed(indexed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logFailed(ex);
        }
    }
}
