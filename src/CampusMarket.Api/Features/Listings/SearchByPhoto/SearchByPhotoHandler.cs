using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.Translations;

namespace CampusMarket.Api.Features.Listings.SearchByPhoto;

// Pure query: the uploaded photo is turned into a CLIP vector once, then two lanes run on it in parallel —
//   visual  → compared with the stored vectors of the photos (ListingPhotoEmbeddings, image↔image cosine),
//   title   → compared with the stored vectors of the titles (ListingTitleEmbeddings, image↔text cosine).
// Filters are the same for both lanes: only Active listings, not blocked by this viewer, not of a suspended
// seller. A listing matched by both lanes shows up only in the visual list (visual signal is stronger).
public sealed class SearchByPhotoHandler(
    IImageEmbedder embedder,
    IPhotoSemanticSearch photoSearch,
    IClipTitleSearch titleSearch,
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

        // The two lanes share the same image vector and the same filters. They run one after the other on
        // purpose: both talk to the same scoped CampusMarketDbContext, and a DbContext is not thread-safe
        // (parallel reads trip EF Core's concurrency detector and the title lane would silently return []).
        var photoRows = await photoSearch.FindAsync(
            embedded.Value, SearchByPhotoQuery.Candidates, SearchByPhotoQuery.MinSimilarity, ct);
        var titleRows = await titleSearch.FindAsync(
            embedded.Value, SearchByPhotoQuery.TitleCandidates, SearchByPhotoQuery.TitleMinSimilarity, ct);

        if (photoRows.Count == 0 && titleRows.Count == 0)
            return new SearchByPhotoResponse([], []);

        var suspendedIds = await members.GetSuspendedIdsAsync(timeProvider.GetUtcNow(), ct);
        var blockedIds = query.ViewerId is { } viewerId
            ? await blocks.GetBlockedIdsAsync(viewerId, ct)
            : new HashSet<Guid>();

        var visualBest = photoRows
            .Where(r => !blockedIds.Contains(r.SellerId) && !suspendedIds.Contains(r.SellerId))
            .GroupBy(r => r.ListingId)
            .Select(g => new { ListingId = g.Key, Distance = g.Min(x => x.Distance) })
            .OrderBy(x => x.Distance)
            .Take(SearchByPhotoQuery.MaxResults)
            .ToList();
        var visualIds = visualBest.Select(x => x.ListingId).ToHashSet();

        // Dedup: a listing already in the visual list is not shown again as a title match.
        var titleBest = titleRows
            .Where(r => !blockedIds.Contains(r.SellerId) && !suspendedIds.Contains(r.SellerId))
            .Where(r => !visualIds.Contains(r.ListingId))
            .OrderBy(r => r.Distance)
            .Take(SearchByPhotoQuery.TitleCandidates)
            .ToList();

        var allIds = visualBest.Select(x => x.ListingId).Concat(titleBest.Select(x => x.ListingId)).Distinct().ToList();
        if (allIds.Count == 0)
            return new SearchByPhotoResponse([], []);

        var allListings = await listings.GetAllAsync(ct);
        var listingsById = allListings.ToDictionary(l => l.Id);

        var visualOrdered = visualBest.Where(x => listingsById.ContainsKey(x.ListingId)).ToList();
        var titleOrdered = titleBest.Where(x => listingsById.ContainsKey(x.ListingId)).ToList();

        var listingIds = visualOrdered.Select(x => x.ListingId)
            .Concat(titleOrdered.Select(x => x.ListingId))
            .ToList();
        var covers = await photos.GetCoversAsync(listingIds, ct);
        var titles = await TranslatedTitles.EnglishAsync(
            translations, query.Lang, listingIds.Select(id => listingsById[id]).ToList(), ct);

        var visualItems = visualOrdered.Select(x => ToItem(listingsById[x.ListingId], x.Distance, covers, titles)).ToList();
        var titleItems = titleOrdered.Select(x => ToItem(listingsById[x.ListingId], x.Distance, covers, titles)).ToList();

        return new SearchByPhotoResponse(visualItems, titleItems);
    }

    private static PhotoMatchItem ToItem(
        Listing l,
        double distance,
        IReadOnlyDictionary<Guid, Photo> covers,
        IReadOnlyDictionary<Guid, string> titles)
    {
        covers.TryGetValue(l.Id, out var cover);
        // Only Active listings pass the filter, so Category, Condition and Price are set.
        return new PhotoMatchItem(
            l.Id,
            titles.GetValueOrDefault(l.Id, l.Title),
            l.Category!.Value,
            l.Condition!.Value,
            l.Price!.Amount,
            Math.Round(1 - distance, 2, MidpointRounding.AwayFromZero),
            cover?.Id);
    }
}
