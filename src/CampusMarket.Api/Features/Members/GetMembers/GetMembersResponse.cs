using System.Text.Json.Serialization;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.GetMembers;

public sealed record GetMembersResponse(
    IReadOnlyList<GetMembersItem> Items, int Count, int TotalCount, int Page, int PageSize, int TotalPages);

// Email is null, and left out of the JSON, unless the caller is an Admin.
public sealed record GetMembersItem(
    Guid Id,
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Email,
    string? AvatarUrl,
    DateTimeOffset MemberSince)
{
    public static GetMembersItem From(Member member, bool includeEmail) => new(
        member.Id,
        member.Name,
        includeEmail ? member.Email.Value : null,
        AvatarUrls.For(member),
        member.CreatedAt);
}
