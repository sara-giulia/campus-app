using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Common.Payments;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Payments.PromoteListing;

public static class PromoteListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/promote", HandleAsync)
            .WithName("PromoteListing")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<PromoteListingResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<PromoteListingCommand, StripeCheckoutSessionResult> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new PromoteListingCommand(id, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(new PromoteListingResponse(result.Value.SessionId, result.Value.Url));
    }
}
