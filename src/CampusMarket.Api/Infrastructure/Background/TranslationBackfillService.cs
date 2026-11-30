using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Infrastructure.Translation;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Background;

// Runs once at startup: the Active listings that have no fresh English translation (the ones published
// before the translation existed, or edited while DeepL was down) are translated in small batches with a
// short pause between them, so the DeepL quota and the database are not hit all at once. It does nothing
// when the translator is the "unavailable" one (Production without DEEPL_API_KEY), stops when the
// quota is used up (Translation.QuotaExceeded), and a failure is only logged.
// Registered only when Translation:BackgroundEnabled is true.
public sealed partial class TranslationBackfillService(
    IServiceScopeFactory scopeFactory,
    IOptions<TranslationOptions> options,
    ILogger<TranslationBackfillService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await BackfillAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(logger, ex);
        }
    }

    private async Task BackfillAsync(CancellationToken ct)
    {
        List<Guid> pending;
        using (var scope = scopeFactory.CreateScope())
        {
            if (scope.ServiceProvider.GetRequiredService<ITranslator>() is UnavailableTranslator)
                return;

            pending = await FindPendingAsync(scope.ServiceProvider, ct);
        }

        if (pending.Count == 0)
        {
            LogNothingToDo(logger);
            return;
        }

        var batchSize = Math.Max(1, options.Value.BackfillBatchSize);
        var pause = TimeSpan.FromSeconds(Math.Max(0, options.Value.BackfillPauseSeconds));
        var translated = 0;
        var stoppedEarly = false;

        foreach (var batch in pending.Chunk(batchSize))
        {
            foreach (var listingId in batch)
            {
                using var scope = scopeFactory.CreateScope();
                var handler = scope.ServiceProvider
                    .GetRequiredService<IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse>>();
                var result = await handler.HandleAsync(
                    new GetListingTranslationQuery(listingId, TranslationLanguages.English, null, IsAdmin: true, OnlyActive: true), ct);

                if (result.IsSuccess)
                    translated++;
                else if (result.Error.Code == TranslationErrors.QuotaExceededCode)
                {
                    stoppedEarly = true;
                    break;
                }
            }

            if (stoppedEarly)
                break;

            await Task.Delay(pause, ct);
        }

        LogDone(logger, translated, pending.Count, stoppedEarly);
    }

    // The Active listings with no English translation, or one made from an older text.
    private static async Task<List<Guid>> FindPendingAsync(IServiceProvider services, CancellationToken ct)
    {
        var listings = (await services.GetRequiredService<IListingRepository>().GetAllAsync(ct))
            .Where(l => l.Status == ListingStatus.Active)
            .ToList();
        var stored = (await services.GetRequiredService<IListingTranslationRepository>()
                .GetManyAsync(listings.Select(l => l.Id).ToList(), TranslationLanguages.English, ct))
            .ToDictionary(t => t.ListingId);

        return listings
            .Where(l => !stored.TryGetValue(l.Id, out var t) || t.SourceHash != ListingTranslation.HashOf(l.Title, l.Description))
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => l.Id)
            .ToList();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Translation backfill: every active listing already has an English translation")]
    private static partial void LogNothingToDo(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Translation backfill: translated {Translated} of {Pending} listings (stopped early: {StoppedEarly})")]
    private static partial void LogDone(ILogger logger, int translated, int pending, bool stoppedEarly);

    [LoggerMessage(Level = LogLevel.Error, Message = "Translation backfill failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
