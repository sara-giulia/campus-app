using System.Security.Claims;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.SavedSearches.CreateSavedSearch;

public static class CreateSavedSearchEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/", HandleAsync)
            .WithName("CreateSavedSearch")
            .RequireAuthorization();
    }

    private static async Task<Results<CreatedAtRoute<SavedSearchResponse>, ProblemHttpResult>> HandleAsync(
        CreateSavedSearchRequest request,
        ClaimsPrincipal user,
        ICommandHandler<CreateSavedSearchCommand, SavedSearchResponse> handler,
        CancellationToken ct)
    {
        var command = new CreateSavedSearchCommand(
            user.GetMemberId(), request.Keyword, request.Category, request.Condition, request.MinPrice, request.MaxPrice);

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        // Location points to the member's saved searches, where the new one is listed.
        return TypedResults.CreatedAtRoute(result.Value, "GetMySavedSearches");
    }
}
