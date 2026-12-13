using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Features.Listings;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Blocks.BlockMember;

public static class BlockMemberEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/block", HandleAsync)
            .WithName("BlockMember")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<BlockMemberCommand, Guid> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new BlockMemberCommand(user.GetMemberId(), id), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        // The search hides the blocked member's listings from now on.
        await ListingsCache.ClearAsync(cache, ct);

        return TypedResults.NoContent();
    }
}
