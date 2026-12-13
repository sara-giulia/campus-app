using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Listings.GetListingById;

public static class GetListingByIdEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}", HandleAsync)
            .WithName("GetListingById");
    }

    private static async Task<Results<Ok<GetListingByIdResponse>, ProblemHttpResult>> HandleAsync(
        [AsParameters] GetListingByIdRequest request,
        ClaimsPrincipal user,
        IQueryHandler<GetListingByIdQuery, GetListingByIdResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetListingByIdQuery(request.Id, user.GetMemberIdOrNull(), user.IsAdmin()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
