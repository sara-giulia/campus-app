using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Conversations.GetConversation;

public static class GetConversationEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}", HandleAsync)
            .WithName("GetConversation")
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<GetConversationResponse>, ProblemHttpResult>> HandleAsync(
        Guid id,
        ClaimsPrincipal user,
        IQueryHandler<GetConversationQuery, GetConversationResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetConversationQuery(user.GetMemberId(), id), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
