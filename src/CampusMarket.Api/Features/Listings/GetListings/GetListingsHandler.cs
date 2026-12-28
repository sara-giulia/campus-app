using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Translations;

namespace CampusMarket.Api.Features.Listings.GetListings;

// With a search, the listings found by words come first and then the ones found by meaning
// (ListingSearch); "relevance" (the default when searching) keeps that order, the other sorts reorder
// all of them. Without a search the default stays "newest". The listings of a suspended member are left out.
public sealed class GetListingsHandler(
    IListingRepository repository, ISemanticSearch semanticSearch, IMemberBlockRepository blocks,
    IMemberRepository members, IListingTranslationRepository translations, TimeProvider timeProvider)
    : IQueryHandler<GetListingsQuery, GetListingsResponse>
{
    public async Task<Result<GetListingsResponse>> HandleAsync(
        GetListingsQuery query, CancellationToken ct)
    {
        if (query.Page < 1)
            return Result<GetListingsResponse>.Failure(
                Error.Validation("Listings.InvalidPage", "Page must be at least 1."));
        if (query.PageSize < 1 || query.PageSize > GetListingsQuery.MaxPageSize)
            return Result<GetListingsResponse>.Failure(
                Error.Validation("Listings.InvalidPageSize",
                    $"Page size must be between 1 and {GetListingsQuery.MaxPageSize}."));
        if (query.MinPrice > query.MaxPrice)
            return Result<GetListingsResponse>.Failure(
                Error.Validation("Listings.InvalidPriceRange",
                    "Minimum price cannot be greater than maximum price."));
        if (query.Sort is not null && !GetListingsQuery.AllowedSorts.Contains(query.Sort))
            return Result<GetListingsResponse>.Failure(
                Error.Validation("Listings.InvalidSort", "Sort must be relevance, newest, price_asc or price_desc."));

        var now = timeProvider.GetUtcNow();
        var listings = await repository.GetAllAsync(ct);
        var allMembers = await members.GetAllAsync(ct);
        var suspendedIds = allMembers
            .Where(m => m.IsSuspended(now))
            .Select(m => m.Id)
            .ToHashSet();
        // The seller-verified set powers two things: the badge on each listing card (SellerStudentVerified
        // on the item), and the VerifiedSellerOnly filter when it is on. One pass, one set, no repeated
        // lookups per listing.
        var verifiedSellerIds = allMembers
            .Where(m => m.IsStudentVerified)
            .Select(m => m.Id)
            .ToHashSet();
        // Only Active listings that have Category, Condition and Price. The domain never publishes a listing
        // without them, but a row changed outside it (a draft from before a migration, a manual fix) must
        // not make the price filter, the price sort or the projection below fail the whole search.
        IEnumerable<Listing> filtered = listings.Where(l =>
            l.Status == ListingStatus.Active && l.IsComplete && !suspendedIds.Contains(l.SellerId));

        if (query.ViewerId is { } viewerId)
        {
            var blockedIds = await blocks.GetBlockedIdsAsync(viewerId, ct);
            filtered = filtered.Where(l => !blockedIds.Contains(l.SellerId));
        }

        if (query.Category is not null)
            filtered = filtered.Where(l => l.Category == query.Category);
        if (query.Condition is not null)
            filtered = filtered.Where(l => l.Condition == query.Condition);
        if (query.MinPrice is not null)
            filtered = filtered.Where(l => l.Price!.Amount >= query.MinPrice);
        if (query.MaxPrice is not null)
            filtered = filtered.Where(l => l.Price!.Amount <= query.MaxPrice);
        if (query.PickupPointId is { } pickupPointId)
            filtered = filtered.Where(l => l.PickupPointId == pickupPointId);
        if (query.VerifiedSellerOnly)
            filtered = filtered.Where(l => verifiedSellerIds.Contains(l.SellerId));

        var found = await SearchAsync(filtered, query.Search?.Trim(), now, ct);

        // Every sort still puts the currently promoted listings first. "relevance" keeps the order
        // computed by SearchAsync (which already pulled promoted ones to the top within each group);
        // the price and "newest" sorts prepend an IsPromotedAt key so the paid promotion is never
        // sent to the back of the list by a user-chosen sort.
        var sorted = (query.Sort switch
        {
            "price_asc" => found.OrderByDescending(f => f.Listing.IsPromotedAt(now)).ThenBy(f => f.Listing.Price!.Amount).ThenBy(f => f.Listing.Id),
            "price_desc" => found.OrderByDescending(f => f.Listing.IsPromotedAt(now)).ThenByDescending(f => f.Listing.Price!.Amount).ThenBy(f => f.Listing.Id),
            "newest" => found.OrderByDescending(f => f.Listing.IsPromotedAt(now)).ThenByDescending(f => f.Listing.CreatedAt).ThenBy(f => f.Listing.Id),
            // relevance, or no sort: the order of SearchAsync
            _ => found.AsEnumerable()
        }).ToList();

        var pageItems = sorted
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();
        var titles = await TranslatedTitles.EnglishAsync(translations, query.Lang, pageItems.Select(f => f.Listing).ToList(), ct);
        var items = pageItems
            .Select(f => GetListingsItem.From(f.Listing, f.Match, now, verifiedSellerIds.Contains(f.Listing.SellerId)) with
            {
                Title = titles.GetValueOrDefault(f.Listing.Id, f.Listing.Title)
            })
            .ToList();

        return new GetListingsResponse(items, items.Count, sorted.Count, query.Page, query.PageSize);
    }

    // Without a search: every filtered listing, promoted first, then the newest.
    private async Task<IReadOnlyList<(Listing Listing, SearchMatch? Match)>> SearchAsync(
        IEnumerable<Listing> filtered, string? search, DateTimeOffset now, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(search))
            return filtered
                .OrderByDescending(l => l.IsPromotedAt(now))
                .ThenByDescending(l => l.CreatedAt)
                .ThenBy(l => l.Id)
                .Select(l => (l, (SearchMatch?)null))
                .ToList();

        IReadOnlyList<SemanticMatch> meaning = search.Length >= ListingSearch.MinLengthForMeaning
            ? await semanticSearch.FindAsync(search, ct)
            : [];

        return ListingSearch.Rank(filtered, search, meaning, now)
            .Select(r => (r.Listing, (SearchMatch?)r.Match))
            .ToList();
    }
}
