using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Auth.Register;

public static class RegisterEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/register", HandleAsync)
            .WithName("Register")
            .RequireRateLimiting("register");
    }

    private static async Task<Results<CreatedAtRoute<RegisterResponse>, ProblemHttpResult>> HandleAsync(
        RegisterRequest request,
        ICommandHandler<RegisterCommand, RegisterResponse> handler,
        CancellationToken ct)
    {
        var command = new RegisterCommand(request.Name, request.Email, request.Password, request.ConfirmPassword);

        var result = await handler.HandleAsync(command, ct);

        if (result.IsFailure)
            return result.Error.ToProblem();

        return TypedResults.CreatedAtRoute(
            result.Value, "GetMemberById", new { id = result.Value.Id });
    }
}

