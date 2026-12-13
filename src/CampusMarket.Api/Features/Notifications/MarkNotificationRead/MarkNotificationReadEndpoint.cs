using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Notifications.MarkNotificationRead;

public static class MarkNotificationReadEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/read", HandleAsync)
            .WithName("MarkNotificationRead")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<MarkNotificationReadCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new MarkNotificationReadCommand(id, user.GetMemberId()), ct);

        // The handler's only failure is Notification.NotFound (unknown, or another member's notification).
        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
