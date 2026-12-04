using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Features.Listings.GetListingTranslation;

namespace CampusMarket.Api.Infrastructure.Background;

// Translates the listings to English one by one, off the request: publishing or updating a listing only
// puts its id in the queue, so the English lists are ready when someone opens them. A failure (DeepL
// down, quota used, no key) is only logged. Registered only when Translation:BackgroundEnabled is true.
public sealed partial class TranslationService(
    IServiceScopeFactory scopeFactory,
    ITranslationQueue queue,
    ILogger<TranslationService> logger)
    : BackgroundService
{
    private static readonly TimeSpan QuotaPause = TimeSpan.FromHours(1);
    private DateTimeOffset _quotaPausedUntil = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // When the app stops the queue is closed and the wait for the next id is cancelled: stopping is a
        // normal end (not a cancelled task).
        await using var stopping = stoppingToken.Register(queue.Complete);
        try
        {
            var enumerator = queue.ReadAllAsync().WithCancellation(stoppingToken).GetAsyncEnumerator();
            try
            {
                while (await enumerator.MoveNextAsync())
                {
                    var listingId = enumerator.Current;

                    // The quota is used up: the listings that wait are not tried (they are translated when someone asks,
                    // or by the backfill at the next start).
                    if (DateTimeOffset.UtcNow < _quotaPausedUntil)
                    {
                        LogPaused(logger, listingId);
                        continue;
                    }

                    await TranslateAsync(listingId, stoppingToken);
                }
            }
            finally
            {
                await enumerator.DisposeAsync();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    private async Task TranslateAsync(Guid listingId, CancellationToken ct)
    {
        // The handler is Scoped (it uses the DbContext): one scope per listing.
        using var scope = scopeFactory.CreateScope();
        var handler = scope.ServiceProvider
            .GetRequiredService<IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse>>();

        try
        {
            // An Admin query: the visibility rules are for requests, here the listing is the seller's own.
            // Draft and hidden listings are skipped by the handler (OnlyActive).
            var result = await handler.HandleAsync(
                new GetListingTranslationQuery(listingId, "en", RequesterId: null, IsAdmin: true, OnlyActive: true), ct);
            if (result.IsSuccess)
                LogTranslated(logger, listingId);
            else if (result.Error.Code == TranslationErrors.QuotaExceededCode)
            {
                _quotaPausedUntil = DateTimeOffset.UtcNow + QuotaPause;
                LogQuota(logger, listingId);
            }
            else
                LogSkipped(logger, listingId, result.Error.Code);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // One failed translation must not stop the others, and never reaches the seller.
            LogFailed(logger, listingId, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Translated listing {ListingId} to English")]
    private static partial void LogTranslated(ILogger logger, Guid listingId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Listing {ListingId} not translated: {Code}")]
    private static partial void LogSkipped(ILogger logger, Guid listingId, string code);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Translation quota used up at listing {ListingId}: no translation for an hour")]
    private static partial void LogQuota(ILogger logger, Guid listingId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Listing {ListingId} not translated: the quota is used up")]
    private static partial void LogPaused(ILogger logger, Guid listingId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Translation failed for listing {ListingId}")]
    private static partial void LogFailed(ILogger logger, Guid listingId, Exception exception);
}
