using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Features.Photos.GetPhotoFile;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.GetAvatarFile;

public static class GetAvatarFileEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // Public, so an <img src> can load it without a token.
        group.MapGet("/{id:guid}/avatar/{avatarId:guid}", (Guid id, Guid avatarId, HttpContext context, IQueryHandler<GetAvatarFileQuery, PhotoFile> handler, CancellationToken ct) =>
                HandleAsync(new GetAvatarFileQuery(id, avatarId), context, handler, ct))
            .WithName("GetAvatarFile");

        group.MapGet("/{id:guid}/avatar/{avatarId:guid}/thumbnail", (Guid id, Guid avatarId, HttpContext context, IQueryHandler<GetAvatarFileQuery, PhotoFile> handler, CancellationToken ct) =>
                HandleAsync(new GetAvatarFileQuery(id, avatarId, Thumbnail: true), context, handler, ct))
            .WithName("GetAvatarThumbnail");
    }

    private static async Task<Results<FileStreamHttpResult, RedirectHttpResult, ProblemHttpResult>> HandleAsync(
        GetAvatarFileQuery query,
        HttpContext context,
        IQueryHandler<GetAvatarFileQuery, PhotoFile> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(query, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        var file = result.Value;
        context.Response.Headers.CacheControl = "public, max-age=86400";

        if (file.RedirectUrl is not null)
            return TypedResults.Redirect(file.RedirectUrl, permanent: false, preserveMethod: false);

        context.Response.Headers.XContentTypeOptions = "nosniff";
        return TypedResults.Stream(file.Content!, file.ContentType);
    }
}
