using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakePhotoCategorySuggester : IPhotoCategorySuggester
{
    public Result<CategorySuggestion> Result { get; set; } = new CategorySuggestion(Category.Electronics, 0.87);

    public int CallCount { get; private set; }

    public byte[]? LastImage { get; private set; }

    public Result<CategorySuggestion> Suggest(byte[] image)
    {
        CallCount++;
        LastImage = image;
        return Result;
    }
}
