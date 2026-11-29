namespace CampusMarket.Api.Common.Search;

// Says how close in meaning a draft is to other listings of the same seller, with the vectors of the
// search by meaning (the stored ones when they match the current text and model, the others computed
// on the fly). The handler picks the candidates and applies the threshold (DuplicateListingOptions).
// Never throws because of the model or the vectors: when the check cannot run, Checked is false and
// the seller publishes without a warning.
public interface IDuplicateListingFinder
{
    // One SemanticMatch per candidate it could compare, in no particular order.
    Task<DuplicateCheck> FindAsync(DuplicateText draft, IReadOnlyList<DuplicateCandidate> candidates, CancellationToken ct);
}

public sealed record DuplicateText(string Title, string? Description);

public sealed record DuplicateCandidate(Guid ListingId, string Title, string? Description);

public sealed record DuplicateCheck(bool Checked, IReadOnlyList<SemanticMatch> Matches)
{
    public static readonly DuplicateCheck NotChecked = new(false, []);
}
