namespace CampusMarket.Api.Features.Views.GetListingStats;

// Daily has one entry for each of the last Days days (UTC), the oldest first, today last, zeros included.
public sealed record GetListingStatsResponse(
    Guid ListingId, int Days, DateOnly From, DateOnly To, ListingStatsCounts Totals, IReadOnlyList<ListingStatsDay> Daily);
