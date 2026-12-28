using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeListingRepository : IListingRepository
{
    public Dictionary<Guid, Listing> Items { get; } = new();

    public bool RejectAdd { get; set; }

    public int AddCount { get; private set; }

    public int UpdateCount { get; private set; }

    public Task<bool> AddAsync(Listing listing, CancellationToken ct = default)
    {
        if (RejectAdd)
            return Task.FromResult(false);

        if (Items.ContainsKey(listing.Id))
            return Task.FromResult(false);

        Items[listing.Id] = listing;
        AddCount++;
        return Task.FromResult(true);
    }

    public Task<Listing?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        Items.TryGetValue(id, out var listing);
        return Task.FromResult(listing);
    }

    public Task<IReadOnlyList<Listing>> GetAllAsync(CancellationToken ct = default)
    {
        GetAllCount++;
        IReadOnlyList<Listing> snapshot = Items.Values.ToList();
        return Task.FromResult(snapshot);
    }

    // The sellers with the Student-verified badge, for ListingSearchFilter.VerifiedSellerOnly: this fake has no
    // members, while EfListingRepository reads the Members table.
    public HashSet<Guid> VerifiedSellerIds { get; } = [];

    public int SearchCount { get; private set; }

    public ListingSearchFilter? LastSearchFilter { get; private set; }

    public ListingSort? LastSearchSort { get; private set; }

    public DateTimeOffset? LastSearchNow { get; private set; }

    public int LastSearchPage { get; private set; }

    public int LastSearchPageSize { get; private set; }

    public int CandidatesCount { get; private set; }

    public ListingSearchFilter? LastCandidatesFilter { get; private set; }

    // When set, SearchAsync returns exactly this page and total, so a test sees what the handler does with them.
    public (IReadOnlyList<Listing> Items, int TotalCount)? SearchResult { get; set; }

    // In memory, like EfListingRepository.SearchAsync: filter, count, promoted first, sort, then page.
    public Task<(IReadOnlyList<Listing> Items, int TotalCount)> SearchAsync(
        ListingSearchFilter filter, ListingSort sort, DateTimeOffset now, int page, int pageSize,
        CancellationToken ct = default)
    {
        SearchCount++;
        LastSearchFilter = filter;
        LastSearchSort = sort;
        LastSearchNow = now;
        LastSearchPage = page;
        LastSearchPageSize = pageSize;
        if (SearchResult is { } result)
            return Task.FromResult(result);

        var matches = Matching(filter);
        var promotedFirst = matches.OrderByDescending(l => l.IsPromotedAt(now));
        var sorted = sort switch
        {
            ListingSort.PriceAsc => promotedFirst.ThenBy(l => l.Price!.Amount),
            ListingSort.PriceDesc => promotedFirst.ThenByDescending(l => l.Price!.Amount),
            _ => promotedFirst.ThenByDescending(l => l.CreatedAt)
        };

        var offset = (long)(page - 1) * pageSize;
        IReadOnlyList<Listing> items = offset >= matches.Count
            ? []
            : sorted.ThenBy(l => l.Id).Skip((int)offset).Take(pageSize).ToList();
        return Task.FromResult((items, matches.Count));
    }

    // Like EfListingRepository.GetSearchCandidatesAsync: every listing that passes the filters.
    public Task<IReadOnlyList<Listing>> GetSearchCandidatesAsync(ListingSearchFilter filter, CancellationToken ct = default)
    {
        CandidatesCount++;
        LastCandidatesFilter = filter;
        IReadOnlyList<Listing> found = Matching(filter);
        return Task.FromResult(found);
    }

    private List<Listing> Matching(ListingSearchFilter filter) =>
        Items.Values
            .Where(l => l.Status == ListingStatus.Active && l.IsComplete)
            .Where(l => !filter.ExcludedSellerIds.Contains(l.SellerId))
            .Where(l => filter.Category is null || l.Category == filter.Category)
            .Where(l => filter.Condition is null || l.Condition == filter.Condition)
            .Where(l => filter.MinPrice is null || l.Price!.Amount >= filter.MinPrice)
            .Where(l => filter.MaxPrice is null || l.Price!.Amount <= filter.MaxPrice)
            .Where(l => filter.PickupPointId is null || l.PickupPointId == filter.PickupPointId)
            .Where(l => !filter.VerifiedSellerOnly || VerifiedSellerIds.Contains(l.SellerId))
            .ToList();

    public void Update(Listing listing)
    {
        Items[listing.Id] = listing;
        UpdateCount++;
    }

    public void Delete(Listing listing)
    {
        Items.Remove(listing.Id);
    }

    // How many times a handler loaded every row; the handlers that were moved to targeted reads must keep it at 0.
    public int GetAllCount { get; private set; }

    // Like EfListingRepository.GetByIdsAsync: the listings that exist; unknown ids are missing.
    public Task<IReadOnlyList<Listing>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        IReadOnlyList<Listing> found = Items.Values.Where(l => ids.Contains(l.Id)).ToList();
        return Task.FromResult(found);
    }

    // Like EfListingRepository.GetActiveBySellerAsync: Active listings of the seller, newest first, then Id.
    public Task<IReadOnlyList<Listing>> GetActiveBySellerAsync(Guid sellerId, CancellationToken ct = default)
    {
        IReadOnlyList<Listing> found = Items.Values
            .Where(l => l.SellerId == sellerId && l.Status == ListingStatus.Active)
            .OrderByDescending(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .ToList();
        return Task.FromResult(found);
    }

    // Like EfListingRepository.CountActiveReservationsAsync.
    public Task<int> CountActiveReservationsAsync(Guid memberId, CancellationToken ct = default) =>
        Task.FromResult(Items.Values
            .SelectMany(l => l.Reservations)
            .Count(r => r.MemberId == memberId && r.Status == ReservationStatus.Active));
}
