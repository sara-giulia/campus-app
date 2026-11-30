using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.Api.Features.AuditLog.GetAuditLog;

// Read-only: the audit log has no endpoint that adds, changes or deletes an entry.
public static class GetAuditLogEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/", Handle)
            .WithName("GetAuditLog")
            .RequireAuthorization("Admin");
    }

    private static async Task<Results<Ok<GetAuditLogResponse>, BadRequest<Error>>> Handle(
        [AsParameters] GetAuditLogRequest request,
        IQueryHandler<GetAuditLogQuery, GetAuditLogResponse> handler,
        CancellationToken ct)
    {
        var query = new GetAuditLogQuery(
            request.Page ?? GetAuditLogQuery.DefaultPage,
            request.PageSize ?? GetAuditLogQuery.DefaultPageSize,
            request.Action,
            request.ActorId,
            request.TargetType,
            request.TargetId,
            request.From,
            request.To);

        var result = await handler.HandleAsync(query, ct);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value)
            : TypedResults.BadRequest(result.Error);
    }
}
