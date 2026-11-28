using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Auth.TwoFactor;

public static class ResendTwoFactorCodeEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/login/resend-code", Handle)
            .WithName("ResendTwoFactorCode")
            .RequireRateLimiting("login");
    }

    private static async Task<Results<NoContent, BadRequest<Error>>> Handle(
        ResendTwoFactorCodeRequest request,
        ICommandHandler<ResendTwoFactorCodeCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new ResendTwoFactorCodeCommand(request.ChallengeId), ct);
        return result.IsFailure ? TypedResults.BadRequest(result.Error) : TypedResults.NoContent();
    }
}
