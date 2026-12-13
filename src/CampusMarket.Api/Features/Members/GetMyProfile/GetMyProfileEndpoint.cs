using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.GetMyProfile;

public static class GetMyProfileEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/me", HandleAsync)
            .WithName("GetMyProfile")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<GetMyProfileResponse>, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<GetMyProfileQuery, GetMyProfileResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetMyProfileQuery(user.GetMemberId()), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
