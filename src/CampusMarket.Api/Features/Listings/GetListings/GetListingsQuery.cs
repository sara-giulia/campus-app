using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Features.Listings.GetListings;

public sealed record GetListingsQuery(
    Category? Category = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    string? Search = null,
    int Page = GetListingsQuery.DefaultPage,
    int PageSize = GetListingsQuery.DefaultPageSize,
    Condition? Condition = null,
    string? Sort = null,
    // The logged-in member, when there is one: the listings of the members they blocked are left out.
    Guid? ViewerId = null,
    // "en": the title is the cached English translation when there is a fresh one, otherwise the original.
    string? Lang = null,
    // Filter: only listings tied to this pickup point. The "closest" sort is client-side,
    // so this is just an exact-match filter (no coordinates reach the server).
    Guid? PickupPointId = null,
    // Filter: only listings posted by a Student-verified seller (Admin, or a university-domain email —
    // see Member.IsStudentVerified). The frontend ticks this box in the search sidebar.
    bool VerifiedSellerOnly = false) : IQuery<GetListingsResponse>
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    // "relevance" (the default when there is a search) keeps the order of ListingSearch; without a search the default is "newest".
    public static readonly string[] AllowedSorts = ["relevance", "newest", "price_asc", "price_desc"];
}
    

