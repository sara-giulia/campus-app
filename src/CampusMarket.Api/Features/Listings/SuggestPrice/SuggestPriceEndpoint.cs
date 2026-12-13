using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.SuggestPrice;

public static class SuggestPriceEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/price-suggestion", HandleAsync)
            .WithName("SuggestPrice")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<SuggestPriceResponse>, ProblemHttpResult>> HandleAsync(
        SuggestPriceRequest request,
        IQueryHandler<SuggestPriceQuery, SuggestPriceResponse> handler,
        CancellationToken ct)
    {
        var query = new SuggestPriceQuery(request.Title, request.Category, request.Condition, request.Description);

        var result = await handler.HandleAsync(query, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
