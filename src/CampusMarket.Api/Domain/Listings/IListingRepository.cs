namespace CampusMarket.Api.Domain.Listings;

public interface IListingRepository
{
    /// <summary>
    /// Adds a listing. Returns false if a listing with the same Id already exists
    /// (nothing is added). The endpoint maps false to 409 Conflict.
    /// </summary>
    Task<bool> AddAsync(Listing listing, CancellationToken ct = default);

    /// <summary>
    /// Returns the listing, or null if it does not exist (the endpoint answers 404).
    /// </summary>
    Task<Listing?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Returns a snapshot of all listings. Changing the returned list
    /// does not change what is stored.
    /// </summary>
    Task<IReadOnlyList<Listing>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// One page of the listings that match the filter and how many match in total. The listings promoted
    /// at this moment (Listing.IsPromotedAt) come first, then the sort applies, then the Id.
    /// A page beyond the last one is empty. Filtered, sorted and paged in the database.
    /// Read-only: not tracked, without the reservations.
    /// </summary>
    Task<(IReadOnlyList<Listing> Items, int TotalCount)> SearchAsync(
        ListingSearchFilter filter, ListingSort sort, DateTimeOffset now, int page, int pageSize,
        CancellationToken ct = default);

    /// <summary>
    /// Every listing that matches the filter, in no particular order, for a text search that is ranked in
    /// memory. Filtered in the database. Read-only: not tracked, without the reservations.
    /// </summary>
    Task<IReadOnlyList<Listing>> GetSearchCandidatesAsync(ListingSearchFilter filter, CancellationToken ct = default);

    /// <summary>
    /// Saves the changes of a listing. Usage: call GetByIdAsync first, answer 404
    /// if it returns null, then call Update with the loaded listing.
    /// </summary>
    void Update(Listing listing);

    /// <summary>
    /// Removes a listing. Usage: call GetByIdAsync first, answer 404
    /// if it returns null, then call Delete with the loaded listing.
    /// </summary>
    void Delete(Listing listing);

    // Targeted reads (load by ids / by seller / count instead of GetAllAsync).

    /// <summary>
    /// The listings with these ids (an id that does not exist is simply missing from the result),
    /// with their reservations, tracked like GetAllAsync.
    /// </summary>
    Task<IReadOnlyList<Listing>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>
    /// The Active listings of one seller, newest first (CreatedAt descending, then Id), with their reservations.
    /// </summary>
    Task<IReadOnlyList<Listing>> GetActiveBySellerAsync(Guid sellerId, CancellationToken ct = default);

    /// <summary>
    /// How many reservations of this member are Active, counted in the database.
    /// </summary>
    Task<int> CountActiveReservationsAsync(Guid memberId, CancellationToken ct = default);
}