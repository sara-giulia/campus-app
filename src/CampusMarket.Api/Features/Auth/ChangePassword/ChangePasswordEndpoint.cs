using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Auth.ChangePassword;

public static class ChangePasswordEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/change-password", HandleAsync)
            .WithName("ChangePassword")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        ChangePasswordRequest request,
        ClaimsPrincipal user,
        ICommandHandler<ChangePasswordCommand, Guid> handler,
        CancellationToken ct)
    {
        var command = new ChangePasswordCommand(
            user.GetMemberId(), request.CurrentPassword, request.NewPassword, request.ConfirmNewPassword);

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}