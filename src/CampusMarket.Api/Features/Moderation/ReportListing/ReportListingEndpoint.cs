using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Moderation.ReportListing;

public static class ReportListingEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{listingId:guid}/reports", HandleAsync)
            .WithName("ReportListing")
            .RequireAuthorization();
    }

    private static async Task<Results<Created<ReportListingResponse>, ProblemHttpResult>> HandleAsync(
        Guid listingId,
        ReportListingRequest request,
        ClaimsPrincipal user,
        ICommandHandler<ReportListingCommand, ReportListingResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new ReportListingCommand(user.GetMemberId(), listingId, request.Reason), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        // No Location: a member cannot read reports back, only Admins see them (grouped per listing).
        return TypedResults.Created((string?)null, result.Value);
    }
}
