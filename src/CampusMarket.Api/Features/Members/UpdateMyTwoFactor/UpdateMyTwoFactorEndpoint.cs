using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.UpdateMyTwoFactor;

public static class UpdateMyTwoFactorEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/me/two-factor", Handle)
            .WithName("UpdateMyTwoFactor")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, NotFound<Error>, BadRequest<Error>>> Handle(
        UpdateMyTwoFactorRequest request,
        ClaimsPrincipal user,
        ICommandHandler<UpdateMyTwoFactorCommand, Guid> handler,
        CancellationToken ct)
    {
        var command = new UpdateMyTwoFactorCommand(user.GetMemberId(), request.Enabled, request.CurrentPassword);
        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.Type == ErrorType.NotFound
                ? TypedResults.NotFound(result.Error)
                : TypedResults.BadRequest(result.Error);

        return TypedResults.NoContent();
    }
}
