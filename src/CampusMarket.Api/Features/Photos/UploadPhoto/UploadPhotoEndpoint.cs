using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Photos;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Photos.UploadPhoto;

public static class UploadPhotoEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        // multipart/form-data with the image in the "file" field. The token is in the Authorization
        // header (no cookies), so the antiforgery check of forms is not needed.
        group.MapPost("/{listingId:guid}/photos", HandleAsync)
            .WithName("UploadPhoto")
            .RequireAuthorization()
            .DisableAntiforgery();
    }

    private static async Task<Results<CreatedAtRoute<PhotoResponse>, ProblemHttpResult>> HandleAsync(
        Guid listingId,
        IFormFile? file,
        ClaimsPrincipal user,
        ICommandHandler<UploadPhotoCommand, PhotoResponse> handler,
        CancellationToken ct)
    {
        var content = await FormFiles.ReadAtMostAsync(file, Photo.MaxSizeBytes + 1, ct);
        var result = await handler.HandleAsync(new UploadPhotoCommand(user.GetMemberId(), listingId, content), ct);

        if (result.IsFailure)
            // The handler reports a storage failure as a Validation error, but it is not the client's fault: 503.
            return result.Error.Code == "Photo.StorageFailed"
                ? result.Error.ToProblem(StatusCodes.Status503ServiceUnavailable)
                : result.Error.ToProblem();

        return TypedResults.CreatedAtRoute(result.Value, "GetPhotoFile", new { id = result.Value.Id });
    }
}
