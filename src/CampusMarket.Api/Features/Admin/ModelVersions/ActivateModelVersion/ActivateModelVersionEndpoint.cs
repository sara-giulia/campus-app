using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.ModelVersions.ActivateModelVersion;

public static class ActivateModelVersionEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/models/{model}/versions/{versionId:guid}/activate", Handle)
            .WithName("ActivateModelVersion")
            .RequireAuthorization("Admin");
    }

    // 204; 404 ModelVersion.NotFound; 400 ModelVersion.Rejected or ModelVersion.Unavailable; 409 ModelVersion.AlreadyActive.
    // An unexpected load failure is a 500 (the handler puts the previous version back first).
    private static async Task<Results<NoContent, NotFound<Error>, BadRequest<Error>, Conflict<Error>>> Handle(
        string model,
        Guid versionId,
        ClaimsPrincipal user,
        ICommandHandler<ActivateModelVersionCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new ActivateModelVersionCommand(model, versionId, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.Type switch
            {
                ErrorType.NotFound => TypedResults.NotFound(result.Error),
                ErrorType.Conflict => TypedResults.Conflict(result.Error),
                _ => TypedResults.BadRequest(result.Error)
            };

        return TypedResults.NoContent();
    }
}
