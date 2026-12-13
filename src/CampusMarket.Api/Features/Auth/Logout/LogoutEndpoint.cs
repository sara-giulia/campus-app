using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Auth.Logout;

public static class LogoutEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/logout", HandleAsync)
            .WithName("Logout");
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        HttpContext http,
        ICommandHandler<LogoutCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new LogoutCommand(RefreshTokenCookie.Read(http.Request)), ct);

        // The cookie goes away even when its token was no longer valid. Not without the guard header,
        // so a request forged elsewhere cannot log the member out. Without that header nothing was read
        // (no token), so the answer is 401 and the cookie stays in the browser.
        if (RefreshTokenCookie.HasGuardHeader(http.Request))
            RefreshTokenCookie.Delete(http);

        if (result.IsFailure)
            return result.Error.ToProblem(StatusCodes.Status401Unauthorized);

        return TypedResults.NoContent();
    }
}