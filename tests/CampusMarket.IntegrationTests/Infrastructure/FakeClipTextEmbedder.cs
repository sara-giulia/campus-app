using CampusMarket.Api.Common.Search;

namespace CampusMarket.IntegrationTests.Infrastructure;

// An IClipTextEmbedder without a model: hands out deterministic unit vectors by default so a title indexed
// with one vector can later be matched by a search that uses the same vector. Tests that care which title
// should match set Vector (or a per-text TitleVectors map) before calling.
public sealed class FakeClipTextEmbedder : IClipTextEmbedder
{
    public const string Name = "fake-clip-text@1";

    public string ModelName => Name;

    // When set, texts are looked up here first (case-insensitive) and only fall back to Vector if missing.
    public Dictionary<string, float[]> TitleVectors { get; } = new(StringComparer.OrdinalIgnoreCase);

    public float[] Vector { get; set; } = FakeImageEmbedder.UnitVectorAt(0);

    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public float[] Embed(string text)
    {
        Interlocked.Increment(ref _calls);
        return TitleVectors.TryGetValue(text.Trim(), out var mapped) ? mapped : Vector;
    }
}
