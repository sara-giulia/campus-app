using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetListingTranslation;

public static class GetListingTranslationEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // Public, like GetListingById: the handler only answers for listings the caller may see.
        group.MapGet("/{id:guid}/translation", HandleAsync)
            .WithName("GetListingTranslation")
            .RequireRateLimiting("translation");
    }

    private static async Task<Results<Ok<GetListingTranslationResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        string? lang,
        ClaimsPrincipal user,
        IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new GetListingTranslationQuery(id, lang ?? "en", user.GetMemberIdOrNull(), user.IsAdmin()), ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
