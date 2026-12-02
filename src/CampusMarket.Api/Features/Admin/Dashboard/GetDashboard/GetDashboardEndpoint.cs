using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;

public static class GetDashboardEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/dashboard", Handle)
            .WithName("GetAdminDashboard")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Ok<GetDashboardResponse>, BadRequest<Error>>> Handle(
        string? period,
        IQueryHandler<GetDashboardQuery, GetDashboardResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetDashboardQuery(period), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : TypedResults.BadRequest(result.Error);
    }
}
