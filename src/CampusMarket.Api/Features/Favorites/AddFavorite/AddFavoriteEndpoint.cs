using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Favorites.AddFavorite;

public static class AddFavoriteEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{listingId:guid}", HandleAsync)
            .WithName("AddFavorite")
            .RequireAuthorization();
    }

    private static async Task<Results<CreatedAtRoute<AddFavoriteResponse>, ProblemHttpResult>> HandleAsync(
        Guid listingId,
        ClaimsPrincipal user,
        ICommandHandler<AddFavoriteCommand, AddFavoriteResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new AddFavoriteCommand(user.GetMemberId(), listingId), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        // Location points to the member's favorites, where the new one is listed.
        return TypedResults.CreatedAtRoute(result.Value, "GetMyFavorites");
    }
}
