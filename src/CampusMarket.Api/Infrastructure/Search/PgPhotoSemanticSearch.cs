using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Search;

// pgvector implementation of IPhotoSemanticSearch: the HNSW index on ListingPhotoEmbeddings does the heavy
// work, the Listings join filters out non-Active listings inside the SQL. Grouping by listing and filtering
// blocked/suspended sellers happens in the handler, on the small result.
public sealed partial class PgPhotoSemanticSearch(
    CampusMarketDbContext db,
    IImageEmbedder embedder,
    ILogger<PgPhotoSemanticSearch> logger) : IPhotoSemanticSearch
{
    public async Task<IReadOnlyList<PhotoSearchCandidate>> FindAsync(
        float[] imageEmbedding, int candidates, double minSimilarity, CancellationToken ct)
    {
        try
        {
            var vector = new Vector(imageEmbedding);
            var maxDistance = 1 - minSimilarity;

            var rows = await (
                    from e in db.ListingPhotoEmbeddings.AsNoTracking()
                    join l in db.Listings on e.ListingId equals l.Id
                    where l.Status == ListingStatus.Active && e.Model == embedder.ModelName
                    let distance = e.Embedding.CosineDistance(vector)
                    where distance <= maxDistance
                    orderby distance
                    select new PhotoSearchCandidate(l.Id, l.SellerId, distance))
                .Take(candidates)
                .ToListAsync(ct);

            return rows;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(logger, ex);
            return [];
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Search by photo failed; returning no matches")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
