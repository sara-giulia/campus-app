using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetListingShare;

public static class GetListingShareEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}/share", HandleAsync)
            .WithName("GetListingShare");
    }

    private static async Task<Results<Ok<GetListingShareResponse>, ProblemHttpResult>> HandleAsync(
        [AsParameters] GetListingShareRequest request,
        ClaimsPrincipal user,
        IQueryHandler<GetListingShareQuery, GetListingShareResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new GetListingShareQuery(request.Id, user.GetMemberIdOrNull(), user.IsAdmin()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
