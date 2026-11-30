using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.AuditLog.GetAuditLog;

// Admins only (the endpoint needs the "Admin" policy). Action and TargetType are names ("MemberSuspended",
// "Member", case-insensitive); an unknown name is a 400. From and To are inclusive. Same paging rules as GetListings.
public sealed record GetAuditLogQuery(
    int Page = GetAuditLogQuery.DefaultPage,
    int PageSize = GetAuditLogQuery.DefaultPageSize,
    string? Action = null,
    Guid? ActorId = null,
    string? TargetType = null,
    string? TargetId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null) : IQuery<GetAuditLogResponse>
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}
