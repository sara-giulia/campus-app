using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetSimilarListings;

public static class GetSimilarListingsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/similar", HandleAsync)
            .WithName("GetSimilarListings");
    }

    private static async Task<Results<Ok<GetSimilarListingsResponse>, ProblemHttpResult>> HandleAsync(
        [AsParameters] GetSimilarListingsRequest request,
        string? lang,
        ClaimsPrincipal user,
        IQueryHandler<GetSimilarListingsQuery, GetSimilarListingsResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetSimilarListingsQuery(request.Id, user.GetMemberIdOrNull(), lang, user.IsAdmin()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
