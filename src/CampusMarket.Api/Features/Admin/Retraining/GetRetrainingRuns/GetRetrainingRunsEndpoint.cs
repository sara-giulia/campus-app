using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRuns;

public static class GetRetrainingRunsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/retraining/runs", HandleAsync)
            .WithName("GetRetrainingRuns")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Ok<GetRetrainingRunsResponse>, ProblemHttpResult>> HandleAsync(
        int? page,
        int? pageSize,
        IQueryHandler<GetRetrainingRunsQuery, GetRetrainingRunsResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetRetrainingRunsQuery(
            page ?? GetRetrainingRunsQuery.DefaultPage,
            pageSize ?? GetRetrainingRunsQuery.DefaultPageSize), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
