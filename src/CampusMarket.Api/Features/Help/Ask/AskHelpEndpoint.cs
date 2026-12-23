using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarket.Api.Features.Help.Ask;

// POST /api/v1/help/ask. Allows anonymous callers (the agent then hides get_my_listings);
// a logged-in caller gets their id passed through so the agent can list their own stuff.
// Rate-limited under the "help-ask" policy registered in CampusMarketSetup.Security.
public static class AskHelpEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/ask", HandleAsync)
            .WithName("AskHelp")
            .RequireRateLimiting("help-ask");
    }

    private static async Task<Results<Ok<AskHelpResponse>, ProblemHttpResult>> HandleAsync(
        ClaimsPrincipal user,
        IQueryHandler<AskHelpQuery, AskHelpResponse> handler,
        [FromBody] AskHelpRequest request,
        CancellationToken ct)
    {
        var history = request.History ?? [];
        var query = new AskHelpQuery(
            request.Message ?? string.Empty,
            history,
            user.GetMemberIdOrNull(),
            request.Lang);

        var result = await handler.HandleAsync(query, ct);
        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : result.Error.ToProblem();
    }
}
