using CampusMarket.Api.Common.CQRS;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.Payments.ListPayments;

public static class ListPaymentsEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", HandleAsync)
            .WithName("ListPayments")
            .RequireAuthorization("Admin");
    }

    private static async Task<Ok<ListPaymentsResponse>> HandleAsync(
        IQueryHandler<ListPaymentsQuery, ListPaymentsResponse> handler,
        CancellationToken ct)
    {
        // The handler never fails: an empty database is a valid state.
        var result = await handler.HandleAsync(new ListPaymentsQuery(), ct);
        return TypedResults.Ok(result.Value);
    }
}
