using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Photos;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.UploadMyAvatar;

public static class UploadMyAvatarEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // multipart/form-data with the image in the "file" field, like the listing photos.
        group.MapPut("/me/avatar", Handle)
            .WithName("UploadMyAvatar")
            .RequireAuthorization()
            .DisableAntiforgery();
    }

    private static async Task<Results<Ok<UploadMyAvatarResponse>, NotFound<Error>, BadRequest<Error>, JsonHttpResult<Error>>> Handle(
        IFormFile? file,
        ClaimsPrincipal user,
        ICommandHandler<UploadMyAvatarCommand, UploadMyAvatarResponse> handler,
        CancellationToken ct)
    {
        var content = await FormFiles.ReadAtMostAsync(file, Photo.MaxSizeBytes + 1, ct);
        var result = await handler.HandleAsync(new UploadMyAvatarCommand(user.GetMemberId(), content), ct);

        if (result.IsFailure)
            return result.Error.Type switch
            {
                ErrorType.NotFound => TypedResults.NotFound(result.Error),
                _ when result.Error.Code == "Photo.StorageFailed" =>
                    TypedResults.Json(result.Error, statusCode: StatusCodes.Status503ServiceUnavailable),
                _ => TypedResults.BadRequest(result.Error)
            };

        return TypedResults.Ok(result.Value);
    }
}
