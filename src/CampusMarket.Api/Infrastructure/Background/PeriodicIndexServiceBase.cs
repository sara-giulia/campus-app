namespace CampusMarket.Api.Infrastructure.Background;

// Marker for indexers the periodic service drives; both ListingTitleIndexer and ListingPhotoIndexer
// implement it with their IndexPendingAsync method, so the base class can call them directly.
public interface IPendingIndexer
{
    Task<int> IndexPendingAsync(CancellationToken ct);
}

// Shared shell for the search-by-photo indexing services: at start it checks that the embedder is wired
// up (otherwise it logs off and stops), then runs one pass and one every Period while the app is alive.
// Derived classes name the embedder to look for and the three log messages; the loop, the scope, the
// exception handling and the logging live here.
public abstract class PeriodicIndexServiceBase<TIndexer>(
    IServiceProvider services,
    IServiceScopeFactory scopeFactory,
    ILogger logger,
    string offMessage,
    string indexedMessage,
    string failedMessage)
    : BackgroundService
    where TIndexer : notnull, IPendingIndexer
{
    // Tests shorten it so the periodic tick fires within the test timeout.
    internal static TimeSpan Period { get; set; } = TimeSpan.FromMinutes(1);

    private static readonly Action<ILogger, string, Exception?> LogOff =
        LoggerMessage.Define<string>(LogLevel.Information, new EventId(1, nameof(LogOff)), "{Message}");

    private static readonly Action<ILogger, int, string, Exception?> LogIndexed =
        LoggerMessage.Define<int, string>(LogLevel.Information, new EventId(2, nameof(LogIndexed)), "Indexed {Count} {What}");

    private static readonly Action<ILogger, string, Exception?> LogFailed =
        LoggerMessage.Define<string>(LogLevel.Error, new EventId(3, nameof(LogFailed)), "{Message}");

    protected abstract bool IsEmbedderReady(IServiceProvider services);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!IsEmbedderReady(services))
        {
            LogOff(logger, offMessage, null);
            return Task.CompletedTask;
        }
        return PeriodicIndexing.RunAsync(Period, IndexAsync, stoppingToken);
    }

    private Task IndexAsync(CancellationToken ct) =>
        PeriodicIndexing.IndexInScopeAsync<TIndexer>(
            scopeFactory,
            static (indexer, token) => indexer.IndexPendingAsync(token),
            count => LogIndexed(logger, count, indexedMessage, null),
            ex => LogFailed(logger, failedMessage, ex),
            ct);
}
