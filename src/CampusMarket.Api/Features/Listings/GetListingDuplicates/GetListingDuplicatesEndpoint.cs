using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetListingDuplicates;

// GET /api/v1/listings/{id}/duplicates: the frontend asks it before publishing a draft and warns the
// seller, who can still publish (POST /{id}/publish does not change). Not cached: the answer is per seller.
public static class GetListingDuplicatesEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/duplicates", HandleAsync)
            .WithName("GetListingDuplicates")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<GetListingDuplicatesResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        IQueryHandler<GetListingDuplicatesQuery, GetListingDuplicatesResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(id, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
