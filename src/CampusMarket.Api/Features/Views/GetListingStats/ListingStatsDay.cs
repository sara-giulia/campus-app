namespace CampusMarket.Api.Features.Views.GetListingStats;

public sealed record ListingStatsDay(DateOnly Date, int Views, int Favorites, int Messages, int Offers);
