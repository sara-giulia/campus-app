using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Members.DeleteMember;

public static class DeleteMemberEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapDelete("/{id:guid}", HandleAsync)
            .WithName("DeleteMember")
            .RequireAuthorization();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        [AsParameters] DeleteMemberRequest request,
        ClaimsPrincipal user,
        ICommandHandler<DeleteMemberCommand, Guid> handler,
        CancellationToken ct)
    {
        var caller = user.AsCurrentMember();
        var result = await handler.HandleAsync(new DeleteMemberCommand(request.Id, caller.MemberId, caller.IsAdmin), ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
