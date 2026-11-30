using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Payments.PromoteListing;

public static class PromoteListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/promote", Handle)
            .WithName("PromoteListing")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<PromoteListingResponse>, NotFound<Error>, BadRequest<Error>, JsonHttpResult<Error>>> Handle(
        Guid id,
        ClaimsPrincipal user,
        ICommandHandler<PromoteListingCommand, StripeCheckoutSessionResult> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new PromoteListingCommand(id, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.Type switch
            {
                ErrorType.NotFound => TypedResults.NotFound(result.Error),
                ErrorType.Forbidden => TypedResults.Json(result.Error, statusCode: StatusCodes.Status403Forbidden),
                _ => TypedResults.BadRequest(result.Error)
            };

        return TypedResults.Ok(new PromoteListingResponse(result.Value.SessionId, result.Value.Url));
    }
}
