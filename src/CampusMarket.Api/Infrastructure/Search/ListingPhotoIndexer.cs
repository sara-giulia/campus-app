using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Search;

// Makes the missing vectors for the search by photo: every photo of an Active listing without a current
// vector reads its file back from the storage, runs it through CLIP and saves the row. The backfill runs
// once at startup for every photo made before the feature existed, and again after a photo was uploaded
// while the model was briefly unavailable (the upload path writes the vector inline, so this is the slow
// safety net, not the hot path).
public sealed partial class ListingPhotoIndexer(
    CampusMarketDbContext db,
    IImageEmbedder embedder,
    IPhotoStorage storage,
    TimeProvider timeProvider,
    ILogger<ListingPhotoIndexer> logger) : IPendingIndexer
{
    // Caps one pass so a cold startup with thousands of photos does not block the service on its first job.
    private const int BatchSize = 50;

    // Returns how many photos got a new vector.
    public async Task<int> IndexPendingAsync(CancellationToken ct)
    {
        // Photos of Active listings that either have no row yet, or whose row was made by another model.
        var pending = await (
                from p in db.Photos.AsNoTracking()
                join l in db.Listings.AsNoTracking() on p.ListingId equals l.Id
                join e in db.ListingPhotoEmbeddings.AsNoTracking() on p.Id equals e.PhotoId into existing
                from e in existing.DefaultIfEmpty()
                where l.Status == ListingStatus.Active && (e == null || e.Model != embedder.ModelName)
                orderby p.CreatedAt descending
                select new { PhotoId = p.Id, p.ListingId, p.FileName, Exists = e != null })
            .Take(BatchSize)
            .ToListAsync(ct);

        var indexed = 0;
        foreach (var photo in pending)
        {
            ct.ThrowIfCancellationRequested();
            if (await IndexOneAsync(photo.PhotoId, photo.ListingId, photo.FileName, photo.Exists, ct))
                indexed++;
        }
        return indexed;
    }

    private async Task<bool> IndexOneAsync(Guid photoId, Guid listingId, string fileName, bool rowExists, CancellationToken ct)
    {
        byte[] content;
        try
        {
            await using var stream = await storage.OpenReadAsync(listingId, fileName, ct);
            if (stream is null)
            {
                LogFileMissing(logger, photoId);
                return false;
            }
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, ct);
            content = buffer.ToArray();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogReadFailed(logger, photoId, ex);
            return false;
        }

        var embedded = embedder.Embed(content);
        if (embedded.IsFailure)
        {
            LogEmbedFailed(logger, photoId, embedded.Error.Code, embedded.Error.Message);
            return false;
        }

        var now = timeProvider.GetUtcNow();
        try
        {
            if (rowExists)
            {
                var row = await db.ListingPhotoEmbeddings.FindAsync([photoId], ct);
                if (row is null)
                    db.ListingPhotoEmbeddings.Add(ListingPhotoEmbedding.Create(photoId, listingId, embedded.Value, embedder.ModelName, now));
                else
                    row.Replace(embedded.Value, embedder.ModelName, now);
            }
            else
            {
                db.ListingPhotoEmbeddings.Add(ListingPhotoEmbedding.Create(photoId, listingId, embedded.Value, embedder.ModelName, now));
            }

            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
        {
            LogSaveFailed(logger, photoId, ex);
            return false;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Photo {PhotoId} has no file in storage; skipped")]
    private static partial void LogFileMissing(ILogger logger, Guid photoId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read photo {PhotoId} from storage for search-by-photo indexing")]
    private static partial void LogReadFailed(ILogger logger, Guid photoId, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Embedding of photo {PhotoId} failed ({Code}: {Reason})")]
    private static partial void LogEmbedFailed(ILogger logger, Guid photoId, string code, string reason);

    [LoggerMessage(Level = LogLevel.Debug, Message = "No vector saved for photo {PhotoId} (deleted meanwhile?)")]
    private static partial void LogSaveFailed(ILogger logger, Guid photoId, Exception exception);
}
