namespace CampusMarket.Api.Domain.Members;

public interface IMemberRepository
{
    /// <summary>
    /// Adds a member. Returns false if a member with the same Id already exists
    /// (nothing is added). The endpoint maps false to 409 Conflict.
    /// </summary>
    Task<bool> AddAsync(Member member, CancellationToken ct = default);

    /// <summary>
    /// Returns the member, or null if it does not exist (the endpoint answers 404).
    /// </summary>
    Task<Member?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Returns a snapshot of all members. Changing the returned list
    /// does not change what is stored.
    /// </summary>
    Task<IReadOnlyList<Member>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// One page of the members that match the filter, in the filter's order, and how many match in total.
    /// Filtered, sorted and paged in the database.
    /// </summary>
    Task<(IReadOnlyList<Member> Items, int TotalCount)> SearchAsync(
        MemberSearchFilter filter, int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// Saves the changes of a member. Usage: call GetByIdAsync first, answer 404
    /// if it returns null, then call Update with the loaded member.
    /// </summary>
    void Update(Member member);

    /// <summary>
    /// Removes a member. Usage: call GetByIdAsync first, answer 404
    /// if it returns null, then call Delete with the loaded member.
    /// </summary>
    void Delete(Member member);

    /// <summary>
    /// The ids of the members suspended at this moment (Member.IsSuspended). Used like the blocks:
    /// the listings of these members are left out of every public query.
    /// </summary>
    Task<IReadOnlySet<Guid>> GetSuspendedIdsAsync(DateTimeOffset now, CancellationToken ct = default);

    /// <summary>
    /// The members whose weekly digest is due at this moment (Member.IsDigestDue), tracked, so
    /// StartNextDigestPeriod on each one is saved by the next CommitAsync.
    /// </summary>
    Task<IReadOnlyList<Member>> GetDigestDueAsync(DateTimeOffset now, CancellationToken ct = default);

    // Targeted reads (load by ids instead of GetAllAsync).

    /// <summary>
    /// The members with these ids (an id that does not exist is simply missing from the result),
    /// loaded in the database. Read-only, not tracked, like GetAllAsync.
    /// </summary>
    Task<IReadOnlyList<Member>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>
    /// The member with this email, or null if there is none. Matched in the database on the
    /// normalized value (Email.Create trims and lower-cases it; it is stored that way), so it finds
    /// exactly what the in-memory m.Email == email did. Read-only, not tracked, like GetAllAsync.
    /// </summary>
    Task<Member?> GetByEmailAsync(Email email, CancellationToken ct = default);

    /// <summary>
    /// Whether a member other than excludedMemberId already has this email (pass null to check every
    /// member, when creating one; pass the member's own id when changing its email). Same matching as
    /// GetByEmailAsync, answered in the database without loading members.
    /// </summary>
    Task<bool> IsEmailTakenAsync(Email email, Guid? excludedMemberId = null, CancellationToken ct = default);
}