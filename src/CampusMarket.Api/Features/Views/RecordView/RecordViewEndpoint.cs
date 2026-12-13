using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Views.RecordView;

public static class RecordViewEndpoint
{
    public const string VisitorHeader = "X-Visitor-Id";

    // Public: a visitor who is not logged in is counted by the random id in X-Visitor-Id.
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/{id:guid}/views", HandleAsync)
            .WithName("RecordListingView");
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id,
        HttpRequest request,
        ClaimsPrincipal user,
        ICommandHandler<RecordViewCommand, bool> handler,
        CancellationToken ct)
    {
        Guid? visitorId = Guid.TryParse(request.Headers[VisitorHeader].ToString(), out var parsed) ? parsed : null;

        var result = await handler.HandleAsync(new RecordViewCommand(id, user.GetMemberIdOrNull(), visitorId), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
