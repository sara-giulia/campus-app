using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.WeeklyDigest.UpdateMyWeeklyDigest;

public static class UpdateMyWeeklyDigestEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("", Handle)
            .WithName("UpdateMyWeeklyDigest")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, NotFound<Error>>> Handle(
        UpdateMyWeeklyDigestRequest request,
        ClaimsPrincipal user,
        ICommandHandler<UpdateMyWeeklyDigestCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new UpdateMyWeeklyDigestCommand(user.GetMemberId(), request.Enabled), ct);

        if (result.IsFailure)
            return TypedResults.NotFound(result.Error);

        return TypedResults.NoContent();
    }
}
