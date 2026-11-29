using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetListingDuplicates;

// GET /api/v1/listings/{id}/duplicates: the frontend asks it before publishing a draft and warns the
// seller, who can still publish (POST /{id}/publish does not change). Not cached: the answer is per seller.
public static class GetListingDuplicatesEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/duplicates", Handle)
            .WithName("GetListingDuplicates")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<GetListingDuplicatesResponse>, NotFound<Error>, BadRequest<Error>, JsonHttpResult<Error>>> Handle(
        Guid id,
        ClaimsPrincipal user,
        IQueryHandler<GetListingDuplicatesQuery, GetListingDuplicatesResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetListingDuplicatesQuery(id, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.Type switch
            {
                ErrorType.NotFound => TypedResults.NotFound(result.Error),
                ErrorType.Forbidden => TypedResults.Json(result.Error, statusCode: StatusCodes.Status403Forbidden),
                _ => TypedResults.BadRequest(result.Error)
            };

        return TypedResults.Ok(result.Value);
    }
}
