using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Translations;

namespace CampusMarket.Api.Features.Listings.GetListings;

// The filters always run in the database. Without a search text the database also sorts, counts and pages.
// With one, the listings found by words come first and then the ones found by meaning (ListingSearch, in
// memory, on the filtered candidates); "relevance" (the default when searching) keeps that order, the other
// sorts reorder all of them. The listings of a suspended member are left out.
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
        var filter = new ListingSearchFilter(
            await GetExcludedSellerIdsAsync(query.ViewerId, now, ct),
            query.Category,
            query.Condition,
            query.MinPrice,
            query.MaxPrice,
            query.PickupPointId,
            query.VerifiedSellerOnly);
        var search = query.Search?.Trim();

        var (found, totalCount) = string.IsNullOrEmpty(search)
            ? await BrowseAsync(filter, query, now, ct)
            : await SearchAsync(filter, search, query, now, ct);

        var pageListings = found.Select(f => f.Listing).ToList();
        var titles = await TranslatedTitles.EnglishAsync(translations, query.Lang, pageListings, ct);
        // The badge on each listing card, only for the sellers on this page.
        var sellers = await members.GetByIdsAsync(pageListings.Select(l => l.SellerId).ToHashSet(), ct);
        var verifiedSellerIds = sellers.Where(m => m.IsStudentVerified).Select(m => m.Id).ToHashSet();
        var items = found
            .Select(f => GetListingsItem.From(f.Listing, f.Match, now, verifiedSellerIds.Contains(f.Listing.SellerId)) with
            {
                Title = titles.GetValueOrDefault(f.Listing.Id, f.Listing.Title)
            })
            .ToList();

        return new GetListingsResponse(items, items.Count, totalCount, query.Page, query.PageSize);
    }

    // Suspended sellers, and the sellers blocked by the viewer when someone is logged in.
    private async Task<IReadOnlySet<Guid>> GetExcludedSellerIdsAsync(
        Guid? viewerId, DateTimeOffset now, CancellationToken ct)
    {
        var suspended = await members.GetSuspendedIdsAsync(now, ct);
        if (viewerId is not { } viewer)
            return suspended;

        var blocked = await blocks.GetBlockedIdsAsync(viewer, ct);
        return suspended.Union(blocked).ToHashSet();
    }

    // Without a search text: "relevance" and no sort mean the newest first.
    private async Task<(IReadOnlyList<(Listing Listing, SearchMatch? Match)> Page, int TotalCount)> BrowseAsync(
        ListingSearchFilter filter, GetListingsQuery query, DateTimeOffset now, CancellationToken ct)
    {
        var sort = query.Sort switch
        {
            "price_asc" => ListingSort.PriceAsc,
            "price_desc" => ListingSort.PriceDesc,
            _ => ListingSort.Newest
        };

        var (listings, totalCount) = await repository.SearchAsync(filter, sort, now, query.Page, query.PageSize, ct);
        return (listings.Select(l => (l, (SearchMatch?)null)).ToList(), totalCount);
    }

    private async Task<(IReadOnlyList<(Listing Listing, SearchMatch? Match)> Page, int TotalCount)> SearchAsync(
        ListingSearchFilter filter, string search, GetListingsQuery query, DateTimeOffset now, CancellationToken ct)
    {
        var candidates = await repository.GetSearchCandidatesAsync(filter, ct);
        IReadOnlyList<SemanticMatch> meaning = search.Length >= ListingSearch.MinLengthForMeaning
            ? await semanticSearch.FindAsync(search, ct)
            : [];
        var ranked = ListingSearch.Rank(candidates, search, meaning, now);

        // Every sort still puts the currently promoted listings first. "relevance" keeps the order of
        // ListingSearch.Rank (which already pulled promoted ones to the top within each group);
        // the price and "newest" sorts prepend an IsPromotedAt key so the paid promotion is never
        // sent to the back of the list by a user-chosen sort.
        IEnumerable<(Listing Listing, SearchMatch Match)> sorted = query.Sort switch
        {
            "price_asc" => ranked.OrderByDescending(r => r.Listing.IsPromotedAt(now)).ThenBy(r => r.Listing.Price!.Amount).ThenBy(r => r.Listing.Id),
            "price_desc" => ranked.OrderByDescending(r => r.Listing.IsPromotedAt(now)).ThenByDescending(r => r.Listing.Price!.Amount).ThenBy(r => r.Listing.Id),
            "newest" => ranked.OrderByDescending(r => r.Listing.IsPromotedAt(now)).ThenByDescending(r => r.Listing.CreatedAt).ThenBy(r => r.Listing.Id),
            // relevance, or no sort
            _ => ranked
        };

        // long: for a very large page the int product overflows to a negative offset, which is the first page.
        var offset = (long)(query.Page - 1) * query.PageSize;
        // Stryker disable once Equality : at exactly ranked.Count, Skip already gives the same empty page and total
        if (offset >= ranked.Count)
            return ([], ranked.Count);

        var page = sorted
            .Skip((int)offset)
            .Take(query.PageSize)
            .Select(r => (r.Listing, (SearchMatch?)r.Match))
            .ToList();
        return (page, ranked.Count);
    }
}
