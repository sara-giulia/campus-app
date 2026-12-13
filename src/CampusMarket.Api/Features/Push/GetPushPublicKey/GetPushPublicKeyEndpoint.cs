using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Push.GetPushPublicKey;

public static class GetPushPublicKeyEndpoint
{
    // Public: the key is meant to be known by every browser.
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/public-key", HandleAsync)
            .WithName("GetPushPublicKey");
    }

    private static async Task<Results<Ok<GetPushPublicKeyResponse>, ProblemHttpResult>> HandleAsync(
        IQueryHandler<GetPushPublicKeyQuery, GetPushPublicKeyResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetPushPublicKeyQuery(), ct);

        if (result.IsFailure)
            // Push.NotConfigured is already Error.Unavailable, so ToProblem maps it to 503.
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
