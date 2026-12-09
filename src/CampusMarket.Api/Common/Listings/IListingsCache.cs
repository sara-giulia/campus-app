namespace CampusMarket.Api.Common.Listings;

// Clears the cached search results (implemented by Features/Listings/ListingsCache).
public interface IListingsCache
{
    Task ClearAsync(CancellationToken ct);
}
