using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Offers.RejectOffer;

public static class RejectOfferEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/reject", HandleAsync)
            .WithName("RejectOffer")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<OfferResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<RejectOfferCommand, OfferResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new RejectOfferCommand(user.GetMemberId(), id), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
