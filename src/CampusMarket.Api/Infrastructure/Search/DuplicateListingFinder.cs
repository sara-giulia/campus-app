using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Search;

// The draft has no vector yet (ListingIndexer only indexes Active listings, after the save), so its
// vector is made here. A candidate uses its stored vector when it was made by the current model from
// the current text; otherwise (published a moment ago, edited after it expired, a new model) it is made
// here too, at most MaxComputed of them, the candidates first in the given order. Nothing is saved:
// this is a check, the indexer stores the vectors. The vectors have length 1, so the cosine is the dot product.
public sealed partial class DuplicateListingFinder(
    CampusMarketDbContext db, ITextEmbedder embedder, ILogger<DuplicateListingFinder> logger) : IDuplicateListingFinder
{
    // A text takes ~30 ms on one core, much more on Render: a seller with many old listings without a
    // current vector must not make the publish wait seconds.
    public const int MaxComputed = 10;

    public async Task<DuplicateCheck> FindAsync(
        DuplicateText draft, IReadOnlyList<DuplicateCandidate> candidates, CancellationToken ct)
    {
        if (candidates.Count == 0)
            return new DuplicateCheck(true, []);

        try
        {
            var ids = candidates.Select(c => c.ListingId).ToList();
            var stored = await db.ListingEmbeddings.AsNoTracking()
                .Where(e => ids.Contains(e.ListingId) && e.Model == embedder.ModelName)
                .Select(e => new { e.ListingId, e.TextHash, e.Embedding })
                .ToDictionaryAsync(e => e.ListingId, ct);

            var target = embedder.EmbedListing(draft.Title, draft.Description);
            var computed = 0;
            var matches = new List<SemanticMatch>(candidates.Count);
            foreach (var candidate in candidates)
            {
                float[] vector;
                if (stored.TryGetValue(candidate.ListingId, out var row)
                    && row.TextHash == ListingEmbedding.HashOf(candidate.Title, candidate.Description))
                {
                    vector = row.Embedding.ToArray();
                }
                else if (computed < MaxComputed)
                {
                    vector = embedder.EmbedListing(candidate.Title, candidate.Description);
                    computed++;
                }
                else
                {
                    continue;
                }

                matches.Add(new SemanticMatch(candidate.ListingId, Dot(target, vector)));
            }

            return new DuplicateCheck(true, matches);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The seller can still publish; only the warning is missing.
            LogFailed(logger, ex);
            return DuplicateCheck.NotChecked;
        }
    }

    private static double Dot(float[] a, float[] b)
    {
        double sum = 0;
        for (var i = 0; i < a.Length; i++)
            sum += (double)a[i] * b[i];
        return Math.Clamp(sum, -1, 1);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Duplicate listing check failed; the seller publishes without a warning")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}

// The model is turned off or its files are missing: no check, no warning.
public sealed class NoDuplicateListingFinder : IDuplicateListingFinder
{
    public Task<DuplicateCheck> FindAsync(
        DuplicateText draft, IReadOnlyList<DuplicateCandidate> candidates, CancellationToken ct) =>
        Task.FromResult(DuplicateCheck.NotChecked);
}
