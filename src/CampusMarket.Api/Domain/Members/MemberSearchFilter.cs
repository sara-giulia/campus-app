namespace CampusMarket.Api.Domain.Members;

public enum MemberSort
{
    NameAsc,
    NameDesc,
    Newest,
    Oldest
}

// Text: part of the name (and of the email when MatchEmail is true), case-insensitive; null = every member.
// ExcludedIds: members left out of the result (suspended, blocked by the viewer).
public sealed record MemberSearchFilter(
    string? Text,
    bool MatchEmail,
    IReadOnlySet<Guid> ExcludedIds,
    MemberSort Sort);
