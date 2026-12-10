using CampusMarket.Api.Common.Search;

namespace CampusMarket.UnitTests.Fakes;

// An IClipTextEmbedder without a model: hands out a deterministic 512-d unit vector so title indexing and
// search both use the same space in a unit test. Tests that care which title matches set Vector before calling.
public sealed class FakeClipTextEmbedder : IClipTextEmbedder
{
    public const string Name = "fake-clip-text@1";

    public string ModelName => Name;

    public float[] Vector { get; set; } = UnitVector(0);

    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public float[] Embed(string text)
    {
        Interlocked.Increment(ref _calls);
        return Vector;
    }

    // One-hot unit vector at the given index: a cheap way to make two titles have distinct, orthogonal vectors.
    public static float[] UnitVector(int index)
    {
        var v = new float[512];
        v[index] = 1f;
        return v;
    }
}
