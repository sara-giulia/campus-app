using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.GetMembers;

// Any logged-in member searches by name; an Admin also by email, sees the emails and the suspended members.
// Q is optional (no Q = every member). Sort: name (default), name_desc, newest, oldest.
public sealed record GetMembersQuery(
    Guid ViewerId,
    bool IsAdmin,
    string? Q = null,
    int Page = GetMembersQuery.DefaultPage,
    int PageSize = GetMembersQuery.DefaultPageSize,
    string? Sort = null) : IQuery<GetMembersResponse>
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxQueryLength = 100;

    public static readonly IReadOnlyDictionary<string, MemberSort> Sorts =
        new Dictionary<string, MemberSort>
        {
            ["name"] = MemberSort.NameAsc,
            ["name_desc"] = MemberSort.NameDesc,
            ["newest"] = MemberSort.Newest,
            ["oldest"] = MemberSort.Oldest
        };
}
