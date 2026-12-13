using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Listings.DeleteListing;

public static class DeleteListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}", HandleAsync)
            .WithName("DeleteListing")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        [AsParameters] DeleteListingRequest request,
        ClaimsPrincipal user,
        ICommandHandler<DeleteListingCommand, Guid> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var caller = user.AsCurrentMember();
        var result = await handler.HandleAsync(new DeleteListingCommand(request.Id, caller.MemberId, caller.IsAdmin), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        await ListingsCache.ClearAsync(cache, ct);

        return TypedResults.NoContent();
    }
}
