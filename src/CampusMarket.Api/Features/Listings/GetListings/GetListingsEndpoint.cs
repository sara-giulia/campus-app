using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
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

    private static async Task<Results<Ok<GetListingsResponse>, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetListingsQuery, GetListingsResponse> handler,
        [AsParameters] GetListingsRequest request,
        CancellationToken ct)
    {
        var query = new GetListingsQuery(
            request.Category,
            request.MinPrice,
            request.MaxPrice,
            request.Search,
            request.Page ?? GetListingsQuery.DefaultPage,
            request.PageSize ?? GetListingsQuery.DefaultPageSize,
            request.Condition,
            request.Sort,
            user.GetMemberIdOrNull(),
            request.Lang,
            request.PickupPointId);

        var result = await handler.HandleAsync(query, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
