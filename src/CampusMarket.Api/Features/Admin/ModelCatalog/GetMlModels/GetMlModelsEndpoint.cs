using CampusMarket.Api.Common.CQRS;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Admin.ModelCatalog.GetMlModels;

public static class GetMlModelsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/models", HandleAsync)
            .WithName("GetMlModels")
            .RequireAuthorization("Admin");
    }

    private static async Task<Ok<GetMlModelsResponse>> HandleAsync(
        IQueryHandler<GetMlModelsQuery, GetMlModelsResponse> handler,
        CancellationToken ct)
    {
        // The handler never fails (see GetMlModelsHandler).
        var result = await handler.HandleAsync(new GetMlModelsQuery(), ct);
        return TypedResults.Ok(result.Value);
    }
}
