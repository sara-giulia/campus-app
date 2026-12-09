using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.SavedSearches.DeleteSavedSearch;

public static class DeleteSavedSearchEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}", Handle)
            .WithName("DeleteSavedSearch")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, NotFound<Error>>> Handle(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<DeleteSavedSearchCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new DeleteSavedSearchCommand(user.GetMemberId(), id), ct);

        if (result.IsFailure)
            return TypedResults.NotFound(result.Error);

        return TypedResults.NoContent();
    }
}
