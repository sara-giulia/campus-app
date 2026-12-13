using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Features.Auth.Login;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Auth.TwoFactor;

public static class VerifyTwoFactorCodeEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/login/verify-code", HandleAsync)
            .WithName("VerifyTwoFactorCode")
            // Same window and burst as POST /auth/login: a code is a second password, so brute force here
            // is the same risk and should trip the same 5-per-minute limit.
            .RequireRateLimiting("login");
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> HandleAsync(
        VerifyTwoFactorCodeRequest request,
        ICommandHandler<VerifyTwoFactorCodeCommand, LoginResponse> handler,
        HttpContext http,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(request.ChallengeId, request.Code), ct);

        // 403 on a suspended account, 400 on a wrong or expired code (Validation): the default mapping.
        if (result.IsFailure)
            return result.Error.ToProblem();

        // A successful verification always has tokens.
        RefreshTokenCookie.Append(http, result.Value.RefreshToken!);

        return TypedResults.Ok(result.Value);
    }
}
