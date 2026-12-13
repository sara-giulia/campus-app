using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Offers.MakeOffer;

public static class MakeOfferEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/offers", HandleAsync)
            .WithName("MakeOffer")
            .RequireAuthorization()
            .AddEndpointFilter<ValidationFilter<OfferAmountRequest>>();
    }

    private static async Task<Results<CreatedAtRoute<MakeOfferResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        OfferAmountRequest request,
        ClaimsPrincipal user,
        ICommandHandler<MakeOfferCommand, MakeOfferResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new MakeOfferCommand(user.GetMemberId(), id, request.Amount ?? 0), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        // Location points to the conversation, where the offer is listed with the messages.
        return TypedResults.CreatedAtRoute(result.Value, "GetConversation", new { id = result.Value.ConversationId });
    }
}
