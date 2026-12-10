using CampusMarket.Api.Common.Search;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeClipTitleSearch : IClipTitleSearch
{
    public List<TitleSearchCandidate> Rows { get; } = new();

    public int CallCount { get; private set; }

    public float[]? LastEmbedding { get; private set; }

    public int LastCandidates { get; private set; }

    public double LastMinSimilarity { get; private set; }

    public Task<IReadOnlyList<TitleSearchCandidate>> FindAsync(
        float[] imageEmbedding, int candidates, double minSimilarity, CancellationToken ct)
    {
        CallCount++;
        LastEmbedding = imageEmbedding;
        LastCandidates = candidates;
        LastMinSimilarity = minSimilarity;
        IReadOnlyList<TitleSearchCandidate> rows = Rows.ToList();
        return Task.FromResult(rows);
    }
}
