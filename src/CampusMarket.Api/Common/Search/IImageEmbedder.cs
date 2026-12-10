using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Common.Search;

// Turns an image into a vector (an embedding): photos of the same object get vectors that point the same
// way, so the search by photo finds listings whose photos look alike even when the texts are very different.
// The vectors have Dimensions numbers and length 1, so the cosine of two of them is just their dot product.
// The implementation runs a pretrained model locally (Infrastructure/ML/ClipPhotoCategorySuggester,
// the image side of CLIP ViT-B/32, the same model already used to suggest the category from a photo).
public interface IImageEmbedder
{
    // Saved next to every vector: when the model changes, the photos are indexed again.
    string ModelName { get; }

    // Photo.InvalidFormat when the image cannot be read, PhotoEmbedding.Unavailable when the model is not there.
    Result<float[]> Embed(byte[] image);
}

public static class ImageEmbedding
{
    // The size of the vectors stored in ListingPhotoEmbeddings ("vector(512)" in the database). Matches the
    // CLIP ViT-B/32 output dimension, which is what ClipPhotoCategorySuggester.Embed returns.
    public const int Dimensions = 512;
}

public sealed class NoImageEmbedder : IImageEmbedder
{
    public static readonly Error Unavailable =
        Error.Validation("PhotoEmbedding.Unavailable", "Search by photo is not available right now.");

    public string ModelName => "none";

    public Result<float[]> Embed(byte[] image) => Result<float[]>.Failure(Unavailable);
}
