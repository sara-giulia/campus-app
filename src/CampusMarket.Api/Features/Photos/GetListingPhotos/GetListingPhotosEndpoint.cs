using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Photos.GetListingPhotos;

public static class GetListingPhotosEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{listingId:guid}/photos", HandleAsync)
            .WithName("GetListingPhotos");
    }

    private static async Task<Results<Ok<GetListingPhotosResponse>, ProblemHttpResult>> HandleAsync(
        Guid listingId,
        ClaimsPrincipal user,
        IQueryHandler<GetListingPhotosQuery, GetListingPhotosResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetListingPhotosQuery(listingId, user.GetMemberIdOrNull(), user.IsAdmin()), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
