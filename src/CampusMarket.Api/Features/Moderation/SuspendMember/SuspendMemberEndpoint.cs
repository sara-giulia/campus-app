using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Features.Listings;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Moderation.SuspendMember;

public static class SuspendMemberEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{memberId:guid}/suspend", HandleAsync)
            .WithName("SuspendMember")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid memberId,
        SuspendMemberRequest request,
        ClaimsPrincipal user,
        ICommandHandler<SuspendMemberCommand, Guid> handler,
        IOutputCacheStore cache,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new SuspendMemberCommand(memberId, user.GetMemberId(), request.Reason, request.Until), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        // The member's listings leave the search at once.
        await ListingsCache.ClearAsync(cache, ct);

        return TypedResults.NoContent();
    }
}
