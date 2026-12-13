using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.SavedSearches.GetMySavedSearches;

public static class GetMySavedSearchesEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", HandleAsync)
            .WithName("GetMySavedSearches")
            .RequireAuthorization();
    }

    // The handler has no failure: a member without searches gets an empty list.
    private static async Task<Ok<GetMySavedSearchesResponse>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetMySavedSearchesQuery, GetMySavedSearchesResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetMySavedSearchesQuery(user.GetMemberId()), ct);

        return TypedResults.Ok(result.Value);
    }
}
