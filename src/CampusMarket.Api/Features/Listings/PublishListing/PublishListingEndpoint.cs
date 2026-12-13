using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Common.Translation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OutputCaching;

namespace CampusMarket.Api.Features.Listings.PublishListing;

public static class PublishListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/publish", HandleAsync)
            .WithName("PublishListing")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<PublishListingCommand, Guid> handler,
        IOutputCacheStore cache,
        ITranslationQueue translationQueue,
        CancellationToken ct)
    {
        var caller = user.AsCurrentMember();
        var result = await handler.HandleAsync(
            new PublishListingCommand(id, caller.MemberId, caller.IsAdmin), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        await ListingsCache.ClearAsync(cache, ct);

        // The English translation is made in the background too, so the English lists are ready.
        translationQueue.Enqueue(id);

        return TypedResults.NoContent();
    }
}
