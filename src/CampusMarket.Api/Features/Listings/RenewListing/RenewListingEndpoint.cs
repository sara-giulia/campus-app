using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Listings.RenewListing;

public static class RenewListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/renew", HandleAsync)
            .WithName("RenewListing")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<RenewListingCommand, Guid> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new RenewListingCommand(id, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        // The listing is back in the search.
        await ListingsCache.ClearAsync(cache, ct);

        return TypedResults.NoContent();
    }
}
