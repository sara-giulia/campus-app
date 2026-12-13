using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Views.GetListingStats;

public static class GetListingStatsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/stats", HandleAsync)
            .WithName("GetListingStats")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<GetListingStatsResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        IQueryHandler<GetListingStatsQuery, GetListingStatsResponse> handler,
        CancellationToken ct,
        int days = GetListingStatsHandler.DefaultDays)
    {
        var caller = user.AsCurrentMember();
        var result = await handler.HandleAsync(new GetListingStatsQuery(id, caller.MemberId, caller.IsAdmin, days), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
