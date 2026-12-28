using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Listings;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarket.Api.Features.Listings.GetListings;

public static class GetListingsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", HandleAsync)
            .WithName("GetListings")
            .CacheOutput(p => p.Expire(TimeSpan.FromSeconds(30)).SetVaryByQuery("*").Tag(ListingsCache.Tag));
    }

    // The search filters, paging and language come in as query-string parameters. They are grouped here so
    // minimal APIs still bind each one from the query (through [AsParameters]) while the handler keeps a
    // short signature. Primitive and enum types in a record bind from the query by default.
    // The explicit [FromQuery(Name = ...)] keeps the camelCase names the OpenAPI document publishes
    // (minPrice, pageSize, ...); without it [AsParameters] would publish the property names (MinPrice).
    public sealed record GetListingsParams(
        [FromQuery(Name = "category")] Category? Category,
        [FromQuery(Name = "minPrice")] decimal? MinPrice,
        [FromQuery(Name = "maxPrice")] decimal? MaxPrice,
        [FromQuery(Name = "search")] string? Search,
        [FromQuery(Name = "condition")] Condition? Condition,
        [FromQuery(Name = "sort")] string? Sort,
        [FromQuery(Name = "page")] int? Page,
        [FromQuery(Name = "pageSize")] int? PageSize,
        [FromQuery(Name = "lang")] string? Lang,
        [FromQuery(Name = "pickupPointId")] Guid? PickupPointId,
        [FromQuery(Name = "verifiedSellerOnly")] bool? VerifiedSellerOnly);

    private static async Task<Results<Ok<GetListingsResponse>, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetListingsQuery, GetListingsResponse> handler,
        [AsParameters] GetListingsParams filters,
        CancellationToken ct)
    {
        var query = new GetListingsQuery(
            filters.Category,
            filters.MinPrice,
            filters.MaxPrice,
            filters.Search,
            filters.Page ?? GetListingsQuery.DefaultPage,
            filters.PageSize ?? GetListingsQuery.DefaultPageSize,
            filters.Condition,
            filters.Sort,
            user.GetMemberIdOrNull(),
            filters.Lang,
            filters.PickupPointId,
            filters.VerifiedSellerOnly ?? false);

        var result = await handler.HandleAsync(query, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
