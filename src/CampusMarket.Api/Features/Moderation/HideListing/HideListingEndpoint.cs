using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Features.Listings;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Moderation.HideListing;

public static class HideListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{listingId:guid}/hide", Handle)
            .WithName("HideListing")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        Guid listingId,
        ClaimsPrincipal user,
        ICommandHandler<HideListingCommand, Guid> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new HideListingCommand(listingId, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        await ListingsCache.ClearAsync(cache, ct);

        return TypedResults.NoContent();
    }
}
