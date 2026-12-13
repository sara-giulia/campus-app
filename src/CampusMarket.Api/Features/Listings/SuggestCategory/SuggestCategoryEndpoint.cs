using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.SuggestCategory;

public static class SuggestCategoryEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/category-suggestion", HandleAsync)
            .WithName("SuggestCategory")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<SuggestCategoryResponse>, ProblemHttpResult>> HandleAsync(
        SuggestCategoryRequest request,
        IQueryHandler<SuggestCategoryQuery, SuggestCategoryResponse> handler,
        CancellationToken ct)
    {
        var query = new SuggestCategoryQuery(request.Title, request.Description);

        var result = await handler.HandleAsync(query, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
