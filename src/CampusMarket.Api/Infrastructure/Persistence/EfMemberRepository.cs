using CampusMarket.Api.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfMemberRepository(CampusMarketDbContext db) : IMemberRepository
{
    public async Task<bool> AddAsync(Member member, CancellationToken ct = default)
    {
        if (await db.Members.AnyAsync(m => m.Id == member.Id, ct))
            return false;

        db.Members.Add(member);
        return true;
    }

    public Task<Member?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Members.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<Member>> GetAllAsync(CancellationToken ct = default) =>
        await db.Members
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task<(IReadOnlyList<Member> Items, int TotalCount)> SearchAsync(
        MemberSearchFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        var query = db.Members.AsNoTracking();

        if (filter.ExcludedIds.Count > 0)
        {
            var excluded = filter.ExcludedIds.ToArray();
            query = query.Where(m => !excluded.Contains(m.Id));
        }

        if (!string.IsNullOrWhiteSpace(filter.Text))
        {
            // % and _ typed by the user are plain characters, not wildcards.
            var pattern = "%" + EscapeLike(filter.Text.Trim()) + "%";
            query = filter.MatchEmail
                ? query.Where(m => EF.Functions.ILike(m.Name, pattern, LikeEscape)
                                   || EF.Functions.ILike((string)(object)m.Email, pattern, LikeEscape))
                : query.Where(m => EF.Functions.ILike(m.Name, pattern, LikeEscape));
        }

        var total = await query.CountAsync(ct);

        var sorted = filter.Sort switch
        {
            MemberSort.NameDesc => query.OrderByDescending(m => m.Name).ThenBy(m => m.Id),
            MemberSort.Newest => query.OrderByDescending(m => m.CreatedAt).ThenBy(m => m.Id),
            MemberSort.Oldest => query.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id),
            _ => query.OrderBy(m => m.Name).ThenBy(m => m.Id)
        };

        var items = await sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    private const string LikeEscape = "\\";

    private static string EscapeLike(string text) =>
        text.Replace(LikeEscape, LikeEscape + LikeEscape)
            .Replace("%", LikeEscape + "%")
            .Replace("_", LikeEscape + "_");

    public void Update(Member member) => db.Members.Update(member);

    public void Delete(Member member) => db.Members.Remove(member);

    // Only the rows with a suspension (few), then the domain decides which one is still running,
    // so the rule (temporary vs permanent, end date) stays in Member.IsSuspended.
    public async Task<IReadOnlySet<Guid>> GetSuspendedIdsAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var suspended = await db.Members
            .AsNoTracking()
            .Where(m => m.SuspendedAt != null)
            .ToListAsync(ct);
        return suspended.Where(m => m.IsSuspended(now)).Select(m => m.Id).ToHashSet();
    }

    public async Task<IReadOnlyList<Member>> GetDigestDueAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var startedBefore = now - Member.DigestPeriod;
        return await db.Members
            .Where(m => m.IsWeeklyDigestEnabled && m.DigestPeriodStart != null && m.DigestPeriodStart <= startedBefore)
            .ToListAsync(ct);
    }

    // Targeted reads (load by ids instead of GetAllAsync).

    // Not tracked, like GetAllAsync: the callers only read names and avatars.
    public async Task<IReadOnlyList<Member>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        var wanted = ids.ToArray();
        return await db.Members
            .AsNoTracking()
            .Where(m => wanted.Contains(m.Id))
            .ToListAsync(ct);
    }

    // Email is stored through the converter as Email.Value (already trimmed and lower-cased by
    // Email.Create), so a plain = on the column is the same ordinal comparison as the record equality the
    // handlers used in memory; it is served by the unique index IX_Members_Email.
    // Not tracked, like GetAllAsync, which these callers used before: LoginHandler saves its changes
    // through Update(member), exactly as it did with the member loaded by GetAllAsync.
    public Task<Member?> GetByEmailAsync(Email email, CancellationToken ct = default) =>
        db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Email == email, ct);

    public Task<bool> IsEmailTakenAsync(Email email, Guid? excludedMemberId = null, CancellationToken ct = default) =>
        excludedMemberId is { } excluded
            ? db.Members.AnyAsync(m => m.Id != excluded && m.Email == email, ct)
            : db.Members.AnyAsync(m => m.Email == email, ct);
}
