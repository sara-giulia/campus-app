namespace CampusMarket.Api.Domain.Listings;

// The order of a listings search. Every order puts the currently promoted listings first and breaks ties by Id.
public enum ListingSort
{
    Newest,
    PriceAsc,
    PriceDesc
}
