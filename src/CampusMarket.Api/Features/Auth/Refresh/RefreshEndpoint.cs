using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Auth.Refresh;

public static class RefreshEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/refresh", HandleAsync)
            .WithName("Refresh");
    }

    private static async Task<Results<Ok<RefreshResponse>, ProblemHttpResult>> HandleAsync(
        HttpContext http,
        ICommandHandler<RefreshCommand, RefreshResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new RefreshCommand(RefreshTokenCookie.Read(http.Request)), ct);

        // Always 401, also for a suspended account (Forbidden, Auth.AccountSuspended): the frontend refresh
        // logic reads the code of this 401 to log the member out.
        if (result.IsFailure)
            return result.Error.ToProblem(StatusCodes.Status401Unauthorized);

        RefreshTokenCookie.Append(http, result.Value.RefreshToken);
        return TypedResults.Ok(result.Value);
    }
}