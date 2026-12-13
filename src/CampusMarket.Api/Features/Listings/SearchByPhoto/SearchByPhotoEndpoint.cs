using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Photos;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.SearchByPhoto;

public static class SearchByPhotoEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // multipart/form-data with the image in the "file" field, like the other photo endpoints. The search
        // works for anyone (no login required); the token is only used to apply the viewer's blocks.
        group.MapPost("/search/photo", HandleAsync)
            .WithName("SearchByPhoto")
            .DisableAntiforgery()
            .RequireRateLimiting("photo-search");
    }

    private static async Task<Results<Ok<SearchByPhotoResponse>, ProblemHttpResult>> HandleAsync(
        IFormFile? file,
        string? lang,
        ClaimsPrincipal user,
        IQueryHandler<SearchByPhotoQuery, SearchByPhotoResponse> handler,
        CancellationToken ct)
    {
        var image = await FormFiles.ReadAtMostAsync(file, Photo.MaxSizeBytes + 1, ct);
        var query = new SearchByPhotoQuery(image, user.GetMemberIdOrNull(), lang, user.IsAdmin());
        var result = await handler.HandleAsync(query, ct);

        if (result.IsFailure)
            // PhotoEmbedding.Unavailable is a Validation error that must answer 503 (the embedder is down),
            // so the status cannot come from error.Type alone.
            return result.Error.Code == NoImageEmbedder.Unavailable.Code
                ? result.Error.ToProblem(StatusCodes.Status503ServiceUnavailable)
                : result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
