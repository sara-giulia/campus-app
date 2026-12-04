using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.Retraining.StartRetraining;

public static class StartRetrainingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/retraining", Handle)
            .WithName("StartRetraining")
            .RequireAuthorization("Admin");
    }

    // 202 { runId } with Location = the run; 400 Retraining.NotEnoughExamples; 409 Retraining.AlreadyRunning;
    // 503 Retraining.Disabled (switched off or not configured) or Retraining.DispatchFailed (the run is then Failed).
    private static async Task<Results<Accepted<StartRetrainingResponse>, BadRequest<Error>, Conflict<Error>, JsonHttpResult<Error>>> Handle(
        ClaimsPrincipal user,
        ICommandHandler<StartRetrainingCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new StartRetrainingCommand(user.GetMemberId()), ct);

        if (result.IsSuccess)
            return TypedResults.Accepted(
                $"/api/v1/admin/ml/retraining/runs/{result.Value}", new StartRetrainingResponse(result.Value));

        return result.Error.Type switch
        {
            ErrorType.Conflict => TypedResults.Conflict(result.Error),
            ErrorType.Unavailable => TypedResults.Json(result.Error, statusCode: StatusCodes.Status503ServiceUnavailable),
            _ => TypedResults.BadRequest(result.Error)
        };
    }
}
