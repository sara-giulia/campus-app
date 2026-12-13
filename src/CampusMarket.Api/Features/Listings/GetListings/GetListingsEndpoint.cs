using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Listings;
using Microsoft.AspNetCore.Http.HttpResults;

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
    public sealed record GetListingsParams(
        Category? Category,
        decimal? MinPrice,
        decimal? MaxPrice,
        string? Search,
        Condition? Condition,
        string? Sort,
        int? Page,
        int? PageSize,
        string? Lang,
        Guid? PickupPointId);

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
            filters.PickupPointId);

        var result = await handler.HandleAsync(query, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
