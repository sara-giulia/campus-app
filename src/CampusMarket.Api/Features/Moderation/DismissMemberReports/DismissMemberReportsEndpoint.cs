using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Moderation.DismissMemberReports;

public static class DismissMemberReportsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{memberId:guid}/dismiss-reports", HandleAsync)
            .WithName("DismissMemberReports")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid memberId,
        ClaimsPrincipal user,
        ICommandHandler<DismissMemberReportsCommand, Guid> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new DismissMemberReportsCommand(memberId, user.GetMemberId()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
