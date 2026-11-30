using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using SkiaSharp;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Opens the image with SkiaSharp (the same errors as the API) and answers by the colour of its centre pixel instead of CLIP; counts its calls.
public sealed class FakePhotoCategorySuggester : IPhotoCategorySuggester
{
    private const long MaxPixels = 40_000_000;

    private static readonly Error InvalidFormat =
        Error.Validation("Photo.InvalidFormat", "Only JPEG, PNG and WebP images are allowed.");

    private static readonly Error TooManyPixels =
        Error.Validation("Photo.TooManyPixels", $"A photo can have at most {MaxPixels / 1_000_000} megapixels.");

    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public Result<CategorySuggestion> Suggest(byte[] image)
    {
        Interlocked.Increment(ref _calls);

        using var data = SKData.CreateCopy(image);
        using var codec = SKCodec.Create(data);
        if (codec is null)
            return Result<CategorySuggestion>.Failure(InvalidFormat);

        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
            return Result<CategorySuggestion>.Failure(TooManyPixels);

        using var bitmap = SKBitmap.Decode(codec);
        if (bitmap is null)
            return Result<CategorySuggestion>.Failure(InvalidFormat);

        return ByColour(bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2));
    }

    // "Mostly" a colour: its channel is clearly above the two others.
    private static CategorySuggestion ByColour(SKColor colour) => colour switch
    {
        _ when IsMostly(colour.Red, colour.Green, colour.Blue) => new CategorySuggestion(Category.Electronics, 0.91),
        _ when IsMostly(colour.Green, colour.Red, colour.Blue) => new CategorySuggestion(Category.Notes, 0.75),
        _ when IsMostly(colour.Blue, colour.Red, colour.Green) => new CategorySuggestion(Category.LabEquipment, 0.40),
        _ => new CategorySuggestion(Category.Other, 0.65)
    };

    private static bool IsMostly(byte main, byte other1, byte other2) => main >= 128 && main > other1 * 2 && main > other2 * 2;
}
