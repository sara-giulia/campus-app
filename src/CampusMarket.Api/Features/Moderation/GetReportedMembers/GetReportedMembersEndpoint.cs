using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Moderation.GetReportedMembers;

public static class GetReportedMembersEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", HandleAsync)
            .WithName("GetReportedMembers")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Ok<GetReportedMembersResponse>, ProblemHttpResult>> HandleAsync(
        IQueryHandler<GetReportedMembersQuery, GetReportedMembersResponse> handler,
        int? page,
        int? pageSize,
        CancellationToken ct)
    {
        var query = new GetReportedMembersQuery(
            page ?? GetReportedMembersQuery.DefaultPage,
            pageSize ?? GetReportedMembersQuery.DefaultPageSize);

        var result = await handler.HandleAsync(query, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
