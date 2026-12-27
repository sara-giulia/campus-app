using CampusMarket.Api.Domain.Members;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeMemberRepository : IMemberRepository
{
    public Dictionary<Guid, Member> Items { get; } = new();

    public bool RejectAdd { get; set; }

    public int UpdateCount { get; private set; }

    public int GetByIdCount { get; private set; }

    public Task<bool> AddAsync(Member member, CancellationToken ct = default)
    {
        if (RejectAdd)
            return Task.FromResult(false);

        if (Items.ContainsKey(member.Id))
            return Task.FromResult(false);

        Items[member.Id] = member;
        return Task.FromResult(true);
    }

    public Task<Member?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        GetByIdCount++;
        Items.TryGetValue(id, out var member);
        return Task.FromResult(member);
    }

    public Task<IReadOnlyList<Member>> GetAllAsync(CancellationToken ct = default)
    {
        GetAllCount++;
        IReadOnlyList<Member> snapshot = Items.Values.ToList();
        return Task.FromResult(snapshot);
    }

    public MemberSearchFilter? LastSearchFilter { get; private set; }

    public int LastSearchPage { get; private set; }

    public int LastSearchPageSize { get; private set; }

    public int SearchCount { get; private set; }

    // In memory, like EfMemberRepository.SearchAsync: exclude, match the text, sort, count, then page.
    public Task<(IReadOnlyList<Member> Items, int TotalCount)> SearchAsync(
        MemberSearchFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        SearchCount++;
        LastSearchFilter = filter;
        LastSearchPage = page;
        LastSearchPageSize = pageSize;

        var matches = Items.Values
            .Where(m => !filter.ExcludedIds.Contains(m.Id))
            .Where(m => MatchesText(m, filter))
            .ToList();

        var sorted = filter.Sort switch
        {
            MemberSort.NameDesc => matches.OrderByDescending(m => m.Name, StringComparer.Ordinal).ThenBy(m => m.Id),
            MemberSort.Newest => matches.OrderByDescending(m => m.CreatedAt).ThenBy(m => m.Id),
            MemberSort.Oldest => matches.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id),
            _ => matches.OrderBy(m => m.Name, StringComparer.Ordinal).ThenBy(m => m.Id)
        };

        IReadOnlyList<Member> items = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Task.FromResult((items, matches.Count));
    }

    private static bool MatchesText(Member member, MemberSearchFilter filter)
    {
        if (string.IsNullOrWhiteSpace(filter.Text))
            return true;

        var text = filter.Text.Trim();
        return member.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
               || (filter.MatchEmail && member.Email.Value.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    public void Update(Member member)
    {
        Items[member.Id] = member;
        UpdateCount++;
    }

    public void Delete(Member member)
    {
        Items.Remove(member.Id);
    }

    // Like EfMemberRepository: the members suspended at this moment (Member.IsSuspended).
    public Task<IReadOnlySet<Guid>> GetSuspendedIdsAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        IReadOnlySet<Guid> ids = Items.Values
            .Where(m => m.IsSuspended(now))
            .Select(m => m.Id)
            .ToHashSet();
        return Task.FromResult(ids);
    }

    // Like EfMemberRepository: the members whose weekly digest is due at this moment (Member.IsDigestDue).
    public Task<IReadOnlyList<Member>> GetDigestDueAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        IReadOnlyList<Member> due = Items.Values.Where(m => m.IsDigestDue(now)).ToList();
        return Task.FromResult(due);
    }

    // How many times a handler loaded every row; the handlers that were moved to targeted reads must keep it at 0.
    public int GetAllCount { get; private set; }

    // Like EfMemberRepository.GetByIdsAsync: the members that exist; unknown ids are missing.
    public Task<IReadOnlyList<Member>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        IReadOnlyList<Member> found = Items.Values.Where(m => ids.Contains(m.Id)).ToList();
        return Task.FromResult(found);
    }

    public int GetByEmailCount { get; private set; }

    public int IsEmailTakenCount { get; private set; }

    public Guid? LastExcludedMemberId { get; private set; }

    // Like EfMemberRepository.GetByEmailAsync: an exact match on the stored, normalized Email
    // (Email.Create already trimmed and lower-cased it), so "ada@ubb.ro.x" is not "ada@ubb.ro".
    public Task<Member?> GetByEmailAsync(Email email, CancellationToken ct = default)
    {
        GetByEmailCount++;
        return Task.FromResult(Items.Values.FirstOrDefault(m => m.Email == email));
    }

    // Like EfMemberRepository.IsEmailTakenAsync: the same match, leaving out excludedMemberId when it is given.
    public Task<bool> IsEmailTakenAsync(Email email, Guid? excludedMemberId = null, CancellationToken ct = default)
    {
        IsEmailTakenCount++;
        LastExcludedMemberId = excludedMemberId;
        return Task.FromResult(Items.Values.Any(m => m.Id != excludedMemberId && m.Email == email));
    }
}
