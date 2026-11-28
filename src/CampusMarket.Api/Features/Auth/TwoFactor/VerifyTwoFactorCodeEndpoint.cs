using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.Auth.Login;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Auth.TwoFactor;

public static class VerifyTwoFactorCodeEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/login/verify-code", Handle)
            .WithName("VerifyTwoFactorCode")
            // Same window and burst as POST /auth/login: a code is a second password, so brute force here
            // is the same risk and should trip the same 5-per-minute limit.
            .RequireRateLimiting("login");
    }

    private static async Task<Results<Ok<LoginResponse>, JsonHttpResult<Error>>> Handle(
        VerifyTwoFactorCodeRequest request,
        ICommandHandler<VerifyTwoFactorCodeCommand, LoginResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new VerifyTwoFactorCodeCommand(request.ChallengeId, request.Code), ct);

        if (result.IsFailure)
            return TypedResults.Json(result.Error, statusCode: result.Error.Type == ErrorType.Forbidden
                ? StatusCodes.Status403Forbidden
                : StatusCodes.Status400BadRequest);

        return TypedResults.Ok(result.Value);
    }
}
