using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeImageEmbedder : IImageEmbedder
{
    public string ModelName { get; set; } = "fake-embedder@1";

    public float[] Vector { get; set; } = Enumerable.Range(0, ImageEmbedding.Dimensions).Select(i => (float)(i * 0.001)).ToArray();

    public Error? FailWith { get; set; }

    public int CallCount { get; private set; }

    public byte[]? LastImage { get; private set; }

    public Result<float[]> Embed(byte[] image)
    {
        CallCount++;
        LastImage = image;
        return FailWith is null ? Result<float[]>.Success(Vector) : Result<float[]>.Failure(FailWith);
    }
}

public sealed class FakeListingPhotoEmbeddingStore : IListingPhotoEmbeddingStore
{
    public List<Entry> Entries { get; } = [];

    public void Add(Guid photoId, Guid listingId, float[] embedding, string model, DateTimeOffset now)
        => Entries.Add(new Entry(photoId, listingId, embedding, model, now));

    public sealed record Entry(Guid PhotoId, Guid ListingId, float[] Embedding, string Model, DateTimeOffset IndexedAt);
}
