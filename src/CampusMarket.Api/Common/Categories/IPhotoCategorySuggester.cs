using CampusMarket.Api.Domain.Common;

namespace CampusMarket.Api.Common.Categories;

// Suggests the category of a listing from a photo (already checked by Photo.CheckImage), with a confidence
// between 0 and 1. The model (CLIP) lives in Infrastructure/ML; without its files NoPhotoCategorySuggester
// is registered and the suggestion is simply not offered.
public interface IPhotoCategorySuggester
{
    // Photo.InvalidFormat when the image cannot be read, Photo.TooManyPixels when it is too large to open,
    // PhotoCategory.Unavailable when the model is not there.
    Result<CategorySuggestion> Suggest(byte[] image);
}

public sealed class NoPhotoCategorySuggester : IPhotoCategorySuggester
{
    public static readonly Error Unavailable =
        Error.Validation("PhotoCategory.Unavailable", "The category cannot be suggested from a photo right now.");

    public Result<CategorySuggestion> Suggest(byte[] image) => Result<CategorySuggestion>.Failure(Unavailable);
}
