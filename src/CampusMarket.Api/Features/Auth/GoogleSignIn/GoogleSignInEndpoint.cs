using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.Auth.Login;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Auth.GoogleSignIn;

public static class GoogleSignInEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/google", HandleAsync)
            .WithName("GoogleSignIn")
            .RequireRateLimiting("login");
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> HandleAsync(
        GoogleSignInRequest request,
        ICommandHandler<GoogleSignInCommand, LoginResponse> handler,
        HttpContext http,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GoogleSignInCommand(request.IdToken), ct);

        // Same shape as POST /auth/login: 403 on a suspended account, 401 on every other failure.
        if (result.IsFailure)
            return result.Error.Type == ErrorType.Forbidden
                ? result.Error.ToProblem()
                : result.Error.ToProblem(StatusCodes.Status401Unauthorized);

        // No refresh token with a two-factor challenge.
        if (result.Value.RefreshToken is { } refreshToken)
            RefreshTokenCookie.Append(http, refreshToken);

        return TypedResults.Ok(result.Value);
    }
}
