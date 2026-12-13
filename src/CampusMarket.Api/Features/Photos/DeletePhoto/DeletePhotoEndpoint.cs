using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Photos.DeletePhoto;

public static class DeletePhotoEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{listingId:guid}/photos/{photoId:guid}", HandleAsync)
            .WithName("DeletePhoto")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid listingId,
        Guid photoId,
        ClaimsPrincipal user,
        ICommandHandler<DeletePhotoCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new DeletePhotoCommand(user.GetMemberId(), listingId, photoId), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
