using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.Listings.GetListingShare;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetListingOgImage;

// GET (and HEAD, which some link checkers send first) /api/v1/listings/{id}/og-image: the JPEG of the share
// preview. Public, cached for a day like the photos.
public static class GetListingOgImageEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapMethods("/{id:guid}/og-image", [HttpMethods.Get, HttpMethods.Head], Handle)
            .WithName("GetListingOgImage");
    }

    private static async Task<Results<FileContentHttpResult, NotFound<Error>>> Handle(
        [AsParameters] GetListingShareRequest request,
        HttpContext context,
        ClaimsPrincipal user,
        IQueryHandler<GetListingOgImageQuery, byte[]> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new GetListingOgImageQuery(request.Id, user.GetMemberIdOrNull(), user.IsAdmin()), ct);

        if (result.IsFailure)
            return TypedResults.NotFound(result.Error);

        context.Response.Headers.CacheControl = "public, max-age=86400";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        return TypedResults.File(result.Value, "image/jpeg");
    }
}
