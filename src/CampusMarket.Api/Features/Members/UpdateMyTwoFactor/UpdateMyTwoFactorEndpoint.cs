using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.UpdateMyTwoFactor;

public static class UpdateMyTwoFactorEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/me/two-factor", HandleAsync)
            .WithName("UpdateMyTwoFactor")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        UpdateMyTwoFactorRequest request,
        ClaimsPrincipal user,
        ICommandHandler<UpdateMyTwoFactorCommand, Guid> handler,
        CancellationToken ct)
    {
        var command = new UpdateMyTwoFactorCommand(user.GetMemberId(), request.Enabled, request.CurrentPassword);
        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
