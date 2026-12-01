using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRun;

public static class GetRetrainingRunEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/retraining/runs/{runId:guid}", Handle)
            .WithName("GetRetrainingRun")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Ok<RetrainingRunItem>, NotFound<Error>>> Handle(
        Guid runId,
        IQueryHandler<GetRetrainingRunQuery, RetrainingRunItem> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetRetrainingRunQuery(runId), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : TypedResults.NotFound(result.Error);
    }
}
