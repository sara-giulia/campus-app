using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Photos;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.UploadMyAvatar;

public static class UploadMyAvatarEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // multipart/form-data with the image in the "file" field, like the listing photos.
        group.MapPut("/me/avatar", HandleAsync)
            .WithName("UploadMyAvatar")
            .RequireAuthorization()
            .DisableAntiforgery();
    }

    private static async Task<Results<Ok<UploadMyAvatarResponse>, ProblemHttpResult>> HandleAsync(
        IFormFile? file,
        ClaimsPrincipal user,
        ICommandHandler<UploadMyAvatarCommand, UploadMyAvatarResponse> handler,
        CancellationToken ct)
    {
        var content = await FormFiles.ReadAtMostAsync(file, Photo.MaxSizeBytes + 1, ct);
        var result = await handler.HandleAsync(new UploadMyAvatarCommand(user.GetMemberId(), content), ct);

        if (result.IsFailure)
            // Photo.StorageFailed is a Validation error that must answer 503 (an outside service failed),
            // so the status cannot come from error.Type alone.
            return result.Error.Code == "Photo.StorageFailed"
                ? result.Error.ToProblem(StatusCodes.Status503ServiceUnavailable)
                : result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
