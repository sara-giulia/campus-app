using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Features.Members.GetMembers;

// Member search, filtered and paged in the database. A member sees what a public profile shows (name, picture,
// since when): the match is on the name only, so an email cannot be guessed letter by letter, and the suspended
// members (their profile is "not found") and the members they blocked are left out. An Admin sees everyone,
// matches the email too and gets it in the result.
public sealed class GetMembersHandler(
    IMemberRepository members,
    IMemberBlockRepository blocks,
    TimeProvider timeProvider)
    : IQueryHandler<GetMembersQuery, GetMembersResponse>
{
    public async Task<Result<GetMembersResponse>> HandleAsync(
        GetMembersQuery query, CancellationToken ct)
    {
        var error = Validate(query);
        if (error is not null)
            return Result<GetMembersResponse>.Failure(error);

        IReadOnlySet<Guid> excluded = new HashSet<Guid>();
        if (!query.IsAdmin)
        {
            var suspended = await members.GetSuspendedIdsAsync(timeProvider.GetUtcNow(), ct);
            var blocked = await blocks.GetBlockedIdsAsync(query.ViewerId, ct);
            excluded = suspended.Union(blocked).ToHashSet();
        }

        var text = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim();
        var sort = query.Sort is null ? MemberSort.NameAsc : GetMembersQuery.Sorts[query.Sort];
        var filter = new MemberSearchFilter(text, query.IsAdmin, excluded, sort);

        var (found, total) = await members.SearchAsync(filter, query.Page, query.PageSize, ct);

        var items = found
            .Select(m => GetMembersItem.From(m, query.IsAdmin))
            .ToList();
        var totalPages = (total + query.PageSize - 1) / query.PageSize;

        return new GetMembersResponse(items, items.Count, total, query.Page, query.PageSize, totalPages);
    }

    private static Error? Validate(GetMembersQuery query)
    {
        if (query.Page < 1)
            return Error.Validation("Members.InvalidPage", "Page must be at least 1.");
        if (query.PageSize < 1 || query.PageSize > GetMembersQuery.MaxPageSize)
            return Error.Validation("Members.InvalidPageSize",
                $"Page size must be between 1 and {GetMembersQuery.MaxPageSize}.");
        if (query.Q is not null && query.Q.Trim().Length > GetMembersQuery.MaxQueryLength)
            return Error.Validation("Members.QueryTooLong",
                $"The search text must have at most {GetMembersQuery.MaxQueryLength} characters.");
        if (query.Sort is not null && !GetMembersQuery.Sorts.ContainsKey(query.Sort))
            return Error.Validation("Members.InvalidSort", "Sort must be name, name_desc, newest or oldest.");
        return null;
    }
}
