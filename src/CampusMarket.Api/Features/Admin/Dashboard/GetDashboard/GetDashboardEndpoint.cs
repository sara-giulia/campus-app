using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;

public static class GetDashboardEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/dashboard", HandleAsync)
            .WithName("GetAdminDashboard")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Ok<GetDashboardResponse>, ProblemHttpResult>> HandleAsync(
        string? period,
        IQueryHandler<GetDashboardQuery, GetDashboardResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetDashboardQuery(period), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
