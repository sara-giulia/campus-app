using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Common.Translation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Listings.UpdateListing;

public static class UpdateListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}", HandleAsync)
            .WithName("UpdateListing")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id,
        UpdateListingRequest request,
        ClaimsPrincipal user,
        ICommandHandler<UpdateListingCommand, Guid> handler,
        IOutputCacheStore cache,
        ITranslationQueue translationQueue,
        CancellationToken ct)
    {
        var caller = user.AsCurrentMember();
        var command = new UpdateListingCommand(
            id, caller.MemberId, caller.IsAdmin,
            request.Title, request.Category, request.Condition, request.Price, request.Description,
            request.SuggestedCategory, request.PickupPointId, request.CustomPickup);

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        await ListingsCache.ClearAsync(cache, ct);

        // The text may have changed: the old translation is stale (SourceHash), the new one is made in the background.
        translationQueue.Enqueue(id);

        return TypedResults.NoContent();
    }
}
