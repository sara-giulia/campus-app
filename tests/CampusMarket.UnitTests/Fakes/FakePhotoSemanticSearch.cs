using CampusMarket.Api.Common.Search;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakePhotoSemanticSearch : IPhotoSemanticSearch
{
    public List<PhotoSearchCandidate> Rows { get; } = new();

    public int CallCount { get; private set; }

    public float[]? LastEmbedding { get; private set; }

    public int LastCandidates { get; private set; }

    public double LastMinSimilarity { get; private set; }

    public Task<IReadOnlyList<PhotoSearchCandidate>> FindAsync(
        float[] imageEmbedding, int candidates, double minSimilarity, CancellationToken ct)
    {
        CallCount++;
        LastEmbedding = imageEmbedding;
        LastCandidates = candidates;
        LastMinSimilarity = minSimilarity;
        IReadOnlyList<PhotoSearchCandidate> rows = Rows.ToList();
        return Task.FromResult(rows);
    }
}
