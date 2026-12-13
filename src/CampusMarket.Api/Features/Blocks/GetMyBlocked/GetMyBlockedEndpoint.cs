using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Blocks.GetMyBlocked;

public static class GetMyBlockedEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/me/blocked", HandleAsync)
            .WithName("GetMyBlocked")
            .RequireAuthorization();
    }

    private static async Task<Ok<GetMyBlockedResponse>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetMyBlockedQuery, GetMyBlockedResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetMyBlockedQuery(user.GetMemberId()), ct);

        return TypedResults.Ok(result.Value);
    }
}
