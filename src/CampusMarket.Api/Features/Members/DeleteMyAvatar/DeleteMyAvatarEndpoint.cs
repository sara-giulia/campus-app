using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.DeleteMyAvatar;

public static class DeleteMyAvatarEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/me/avatar", HandleAsync)
            .WithName("DeleteMyAvatar")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        ICommandHandler<DeleteMyAvatarCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new DeleteMyAvatarCommand(user.GetMemberId()), ct);

        return result.IsSuccess
            ? TypedResults.NoContent()
            : result.Error.ToProblem();
    }
}
