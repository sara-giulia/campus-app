using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.ModelVersions.GetModelVersions;

public static class GetModelVersionsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/models/{model}/versions", Handle)
            .WithName("GetModelVersions")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Ok<GetModelVersionsResponse>, NotFound<Error>>> Handle(
        string model,
        IQueryHandler<GetModelVersionsQuery, GetModelVersionsResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetModelVersionsQuery(model), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : TypedResults.NotFound(result.Error);
    }
}
