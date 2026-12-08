using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Push.GetPushPublicKey;

public static class GetPushPublicKeyEndpoint
{
    // Public: the key is meant to be known by every browser.
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/public-key", Handle)
            .WithName("GetPushPublicKey");
    }

    private static async Task<Results<Ok<GetPushPublicKeyResponse>, JsonHttpResult<Error>>> Handle(
        IQueryHandler<GetPushPublicKeyQuery, GetPushPublicKeyResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetPushPublicKeyQuery(), ct);

        if (result.IsFailure)
            return TypedResults.Json(result.Error, statusCode: StatusCodes.Status503ServiceUnavailable);

        return TypedResults.Ok(result.Value);
    }
}
