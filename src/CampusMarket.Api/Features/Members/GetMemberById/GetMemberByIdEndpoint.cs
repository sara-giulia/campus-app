using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.GetMemberById;

public static class GetMemberByIdEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/{id:guid}", HandleAsync)
            .WithName("GetMemberById");
    }

    private static async Task<Results<Ok<GetMemberByIdResponse>, ProblemHttpResult>> HandleAsync(
        [AsParameters] GetMemberByIdRequest request,
        ClaimsPrincipal user,
        IQueryHandler<GetMemberByIdQuery, GetMemberByIdResponse> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(
            new GetMemberByIdQuery(request.Id, user.GetMemberIdOrNull(), user.IsAdmin()), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.Ok(result.Value);
    }
}
