using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Search;

// pgvector implementation of IClipTitleSearch: the HNSW index on ListingTitleEmbeddings does the heavy
// work, the Listings join filters out non-Active listings inside the SQL. Blocked/suspended filtering
// and dedup against the visual lane happen in the handler.
public sealed partial class PgClipTitleSearch(
    CampusMarketDbContext db,
    IClipTextEmbedder embedder,
    ILogger<PgClipTitleSearch> logger) : IClipTitleSearch
{
    public async Task<IReadOnlyList<TitleSearchCandidate>> FindAsync(
        float[] imageEmbedding, int candidates, double minSimilarity, CancellationToken ct)
    {
        try
        {
            var vector = new Vector(imageEmbedding);
            var maxDistance = 1 - minSimilarity;

            var rows = await (
                    from e in db.ListingTitleEmbeddings.AsNoTracking()
                    join l in db.Listings on e.ListingId equals l.Id
                    where l.Status == ListingStatus.Active && e.Model == embedder.ModelName
                    let distance = e.Embedding.CosineDistance(vector)
                    where distance <= maxDistance
                    orderby distance
                    select new TitleSearchCandidate(l.Id, l.SellerId, distance))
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

    [LoggerMessage(Level = LogLevel.Error, Message = "Search by title (from a photo) failed; returning no matches")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}

public sealed class NoClipTitleSearch : IClipTitleSearch
{
    public Task<IReadOnlyList<TitleSearchCandidate>> FindAsync(
        float[] imageEmbedding, int candidates, double minSimilarity, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<TitleSearchCandidate>>([]);
}
