using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.GetMembers;

public static class GetMembersEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", Handle)
            .WithName("GetMembers")
            // Any logged-in member; what they see depends on the role (GetMembersHandler).
            .RequireAuthorization();
    }

    private static async Task<Results<Ok<GetMembersResponse>, BadRequest<Error>>> Handle(
        [AsParameters] GetMembersRequest request,
        ClaimsPrincipal user,
        IQueryHandler<GetMembersQuery, GetMembersResponse> handler,
        CancellationToken ct)
    {
        var query = new GetMembersQuery(
            user.GetMemberId(),
            user.IsAdmin(),
            request.Q,
            request.Page ?? GetMembersQuery.DefaultPage,
            request.PageSize ?? GetMembersQuery.DefaultPageSize,
            request.Sort);

        var result = await handler.HandleAsync(query, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : TypedResults.BadRequest(result.Error);
    }
}
