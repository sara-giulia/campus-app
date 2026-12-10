using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.IntegrationTests.Infrastructure;

// An IImageEmbedder without a model: every image gets the same deterministic unit vector by default, so the
// tests know that a photo indexed on upload will be considered similar by a later search that uses the same
// (unprocessed) upload. A test can set Vector to a specific vector or FailWith to simulate a model failure.
public sealed class FakeImageEmbedder : IImageEmbedder
{
    public const string Name = "fake-image-embedder@1";

    public string ModelName => Name;

    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public Error? FailWith { get; set; }

    // The single unit vector used by every Embed call; a test can swap it to make two images "different".
    public float[] Vector { get; set; } = UnitVectorAt(0);

    public Result<float[]> Embed(byte[] image)
    {
        Interlocked.Increment(ref _calls);
        if (FailWith is not null)
            return Result<float[]>.Failure(FailWith);
        return Vector;
    }

    public static float[] UnitVectorAt(int index)
    {
        var vector = new float[ImageEmbedding.Dimensions];
        vector[Math.Abs(index) % ImageEmbedding.Dimensions] = 1f;
        return vector;
    }
}
