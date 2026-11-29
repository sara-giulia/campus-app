using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetListingTranslation;

public static class GetListingTranslationEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // Public, like GetListingById: the handler only answers for listings the caller may see.
        group.MapGet("/{id:guid}/translation", Handle)
            .WithName("GetListingTranslation")
            .RequireRateLimiting("translation");
    }

    private static async Task<Results<Ok<GetListingTranslationResponse>, NotFound<Error>, BadRequest<Error>, JsonHttpResult<Error>>> Handle(
        Guid id,
        string? lang,
        ClaimsPrincipal user,
        IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new GetListingTranslationQuery(id, lang ?? "en", user.GetMemberIdOrNull(), user.IsAdmin()), ct);

        if (result.IsSuccess)
            return TypedResults.Ok(result.Value);

        return result.Error.Type switch
        {
            ErrorType.NotFound => TypedResults.NotFound(result.Error),
            ErrorType.Unavailable => TypedResults.Json(result.Error, statusCode: StatusCodes.Status503ServiceUnavailable),
            _ => TypedResults.BadRequest(result.Error)
        };
    }
}
