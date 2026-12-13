using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRun;

public static class GetRetrainingRunEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/retraining/runs/{runId:guid}", HandleAsync)
            .WithName("GetRetrainingRun")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Ok<RetrainingRunItem>, ProblemHttpResult>> HandleAsync(
        Guid runId,
        IQueryHandler<GetRetrainingRunQuery, RetrainingRunItem> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetRetrainingRunQuery(runId), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
