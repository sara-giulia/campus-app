using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Features.Listings.SuggestCategory;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.SuggestPhotoCategory;

public static class SuggestPhotoCategoryEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // multipart/form-data with the image in the "file" field, like an upload. The token is in the
        // Authorization header (no cookies), so the antiforgery check of forms is not needed.
        group.MapPost("/category-suggestion/photo", HandleAsync)
            .WithName("SuggestPhotoCategory")
            .RequireAuthorization()
            .DisableAntiforgery();
    }

    private static async Task<Results<Ok<SuggestCategoryResponse>, ProblemHttpResult>> HandleAsync(
        IFormFile? file,
        IQueryHandler<SuggestPhotoCategoryQuery, SuggestCategoryResponse> handler,
        CancellationToken ct)
    {
        var image = await FormFiles.ReadAtMostAsync(file, Photo.MaxSizeBytes + 1, ct);
        var result = await handler.HandleAsync(new SuggestPhotoCategoryQuery(image), ct);

        if (result.IsFailure)
            // PhotoCategory.Unavailable is a Validation error that must answer 503 (the suggester is down),
            // so the status cannot come from error.Type alone.
            return result.Error.Code == NoPhotoCategorySuggester.Unavailable.Code
                ? result.Error.ToProblem(StatusCodes.Status503ServiceUnavailable)
                : result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
