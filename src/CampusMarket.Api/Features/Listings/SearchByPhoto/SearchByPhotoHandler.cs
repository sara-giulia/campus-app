using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.Translations;

namespace CampusMarket.Api.Features.Listings.SearchByPhoto;

// Pure query: the uploaded photo is turned into a CLIP vector, the vector is compared with the stored
// vectors of the photos (ListingPhotoEmbeddings) by cosine distance (<=> in pgvector, HNSW index), and the
// listings whose best matching photo is closest come back first. One listing can have more than one photo
// close to the search, so the photos are grouped by listing and each listing keeps its best score.
// Filters, the same as the rest of the search: only Active listings, not blocked by this viewer, not of a
// suspended seller; a listing the viewer cannot see is not suggested.
public sealed class SearchByPhotoHandler(
    IImageEmbedder embedder,
    IPhotoSemanticSearch photoSearch,
    IListingRepository listings,
    IPhotoRepository photos,
    IMemberBlockRepository blocks,
    IMemberRepository members,
    IListingTranslationRepository translations,
    TimeProvider timeProvider)
    : IQueryHandler<SearchByPhotoQuery, SearchByPhotoResponse>
{
    public async Task<Result<SearchByPhotoResponse>> HandleAsync(SearchByPhotoQuery query, CancellationToken ct)
    {
        var imageError = Photo.CheckImage(query.Image);
        if (imageError is not null)
            return Result<SearchByPhotoResponse>.Failure(imageError);

        var embedded = embedder.Embed(query.Image);
        if (embedded.IsFailure)
            return Result<SearchByPhotoResponse>.Failure(embedded.Error);

        var rows = await photoSearch.FindAsync(
            embedded.Value, SearchByPhotoQuery.Candidates, SearchByPhotoQuery.MinSimilarity, ct);

        if (rows.Count == 0)
            return new SearchByPhotoResponse([]);

        var suspendedIds = await members.GetSuspendedIdsAsync(timeProvider.GetUtcNow(), ct);
        var blockedIds = query.ViewerId is { } viewerId
            ? await blocks.GetBlockedIdsAsync(viewerId, ct)
            : new HashSet<Guid>();

        // Keep the best (smallest distance) per listing, drop blocked and suspended sellers.
        var bestByListing = rows
            .Where(r => !blockedIds.Contains(r.SellerId) && !suspendedIds.Contains(r.SellerId))
            .GroupBy(r => r.ListingId)
            .Select(g => new { ListingId = g.Key, Distance = g.Min(x => x.Distance) })
            .OrderBy(x => x.Distance)
            .Take(SearchByPhotoQuery.MaxResults)
            .ToList();

        if (bestByListing.Count == 0)
            return new SearchByPhotoResponse([]);

        var allListings = await listings.GetAllAsync(ct);
        var listingsById = allListings.ToDictionary(l => l.Id);
        var ordered = bestByListing
            .Where(x => listingsById.ContainsKey(x.ListingId))
            .ToList();

        if (ordered.Count == 0)
            return new SearchByPhotoResponse([]);

        var listingIds = ordered.Select(x => x.ListingId).ToList();
        var covers = await photos.GetCoversAsync(listingIds, ct);
        var titles = await TranslatedTitles.EnglishAsync(translations, query.Lang, ordered.Select(x => listingsById[x.ListingId]).ToList(), ct);

        var items = ordered
            .Select(x =>
            {
                var l = listingsById[x.ListingId];
                covers.TryGetValue(l.Id, out var cover);
                return new PhotoMatchItem(
                    l.Id,
                    titles.GetValueOrDefault(l.Id, l.Title),
                    // Only Active listings pass the filter, so all three are set.
                    l.Category!.Value,
                    l.Condition!.Value,
                    l.Price!.Amount,
                    Math.Round(1 - x.Distance, 2, MidpointRounding.AwayFromZero),
                    cover?.Id);
            })
            .ToList();

        return new SearchByPhotoResponse(items);
    }
}
