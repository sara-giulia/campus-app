using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Listings;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Categories.UpdateCategory;

public static class UpdateCategoryEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{category}", HandleAsync)
            .WithName("UpdateCategory")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        string category,
        UpdateCategoryRequest request,
        ClaimsPrincipal user,
        ICommandHandler<UpdateCategoryCommand, Category> handler,
        CancellationToken ct)
    {
        var command = new UpdateCategoryCommand(
            category, request.DisplayName, request.Description, request.IsActive, user.GetMemberId());

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.NoContent();
    }
}
