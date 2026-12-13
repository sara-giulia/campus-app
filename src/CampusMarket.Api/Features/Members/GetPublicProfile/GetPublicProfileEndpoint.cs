using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.GetPublicProfile;

public static class GetPublicProfileEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/profile", HandleAsync)
            .WithName("GetPublicProfile");
    }

    private static async Task<Results<Ok<GetPublicProfileResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        IQueryHandler<GetPublicProfileQuery, GetPublicProfileResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetPublicProfileQuery(id, user.IsAdmin()), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
