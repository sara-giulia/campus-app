using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Search;

// Keeps one CLIP text vector per Active listing's title, for the title lane of the search by photo. Uses the
// same signal/backfill shape as ListingIndexer (the search by meaning), independent of it: titles are indexed
// into the 512-d CLIP space and compared with image CLIP vectors, while ListingEmbedding uses the 768-d Gemma
// space for word-matching listings. Reserved or Sold listings keep their row until the listing itself goes
// away (cascade on ListingId).
public sealed partial class ListingTitleIndexer(
    CampusMarketDbContext db,
    IClipTextEmbedder embedder,
    TimeProvider timeProvider,
    ILogger<ListingTitleIndexer> logger) : IPendingIndexer
{
    // Caps one pass so a cold startup with thousands of listings does not block the service on its first job.
    // Tests shrink it so the batch-size break fires without seeding hundreds of listings.
    internal static int BatchSize { get; set; } = 200;

    // Returns how many titles got a new vector.
    public async Task<int> IndexPendingAsync(CancellationToken ct)
    {
        var listings = await db.Listings.AsNoTracking()
            .Where(l => l.Status == ListingStatus.Active)
            .Select(l => new { l.Id, l.Title })
            .Take(BatchSize * 2)
            .ToListAsync(ct);
        var stored = await db.ListingTitleEmbeddings.AsNoTracking()
            .Select(e => new { e.ListingId, e.Model, e.TextHash })
            .ToDictionaryAsync(e => e.ListingId, ct);

        var indexed = 0;
        foreach (var listing in listings)
        {
            if (indexed >= BatchSize)
                break;
            ct.ThrowIfCancellationRequested();

            var hash = ListingTitleEmbedding.HashOf(listing.Title);
            if (stored.TryGetValue(listing.Id, out var current) && current.Model == embedder.ModelName && current.TextHash == hash)
                continue;

            var vector = embedder.Embed(listing.Title);
            if (await SaveAsync(listing.Id, vector, hash, ct))
                indexed++;
        }
        return indexed;
    }

    private async Task<bool> SaveAsync(Guid listingId, float[] vector, string hash, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var row = await db.ListingTitleEmbeddings.FindAsync([listingId], ct);
        if (row is null)
            db.ListingTitleEmbeddings.Add(ListingTitleEmbedding.Create(listingId, vector, embedder.ModelName, hash, now));
        else
            row.Replace(vector, embedder.ModelName, hash, now);

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
        {
            LogSkipped(logger, listingId, ex);
            return false;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "No title vector saved for listing {ListingId} (deleted meanwhile?)")]
    private static partial void LogSkipped(ILogger logger, Guid listingId, Exception exception);
}
