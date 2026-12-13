using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Features.Photos.GetListingPhotos;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Photos.ReorderPhotos;

public static class ReorderPhotosEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{listingId:guid}/photos/order", HandleAsync)
            .WithName("ReorderPhotos")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<GetListingPhotosResponse>, ProblemHttpResult>> HandleAsync(
        Guid listingId,
        ReorderPhotosRequest request,
        ClaimsPrincipal user,
        ICommandHandler<ReorderPhotosCommand, GetListingPhotosResponse> handler,
        CancellationToken ct)
    {
        var caller = user.AsCurrentMember();
        var command = new ReorderPhotosCommand(caller.MemberId, caller.IsAdmin, listingId, request.PhotoIds ?? []);
        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
