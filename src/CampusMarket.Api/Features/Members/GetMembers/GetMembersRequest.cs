namespace CampusMarket.Api.Features.Members.GetMembers;

/// <summary>
/// The query string of GET /api/v1/members. Every field is optional.
/// </summary>
public sealed record GetMembersRequest(string? Q, int? Page, int? PageSize, string? Sort);
