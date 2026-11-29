using CampusMarket.Api.Common.Search;

namespace CampusMarket.UnitTests.Fakes;

// Stands in for the embedding model: every title has a known vector set by the test, and the similarity
// is the dot product of the draft's vector and the candidate's vector (the real vectors have length 1, so
// this is the cosine). A candidate whose title has no vector is not compared (like one the real finder
// could not compute). ExtraMatches are added as they are, to return an id that is not a candidate.
// Checked false returns DuplicateCheck.NotChecked (the model is off or failed).
public sealed class FakeDuplicateListingFinder : IDuplicateListingFinder
{
    public Dictionary<string, double[]> Vectors { get; } = new();

    public List<SemanticMatch> ExtraMatches { get; } = [];

    public bool Checked { get; set; } = true;

    public int CallCount { get; private set; }

    public DuplicateText? LastDraft { get; private set; }

    public IReadOnlyList<DuplicateCandidate> LastCandidates { get; private set; } = [];

    public Task<DuplicateCheck> FindAsync(
        DuplicateText draft, IReadOnlyList<DuplicateCandidate> candidates, CancellationToken ct)
    {
        CallCount++;
        LastDraft = draft;
        LastCandidates = candidates.ToList();

        if (!Checked)
            return Task.FromResult(DuplicateCheck.NotChecked);

        var target = Vectors[draft.Title];
        var matches = candidates
            .Where(c => Vectors.ContainsKey(c.Title))
            .Select(c => new SemanticMatch(c.ListingId, Vectors[c.Title].Zip(target, (a, b) => a * b).Sum()))
            .Concat(ExtraMatches)
            .ToList();

        return Task.FromResult(new DuplicateCheck(true, matches));
    }
}
