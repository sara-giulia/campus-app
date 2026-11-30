using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Common.Categories;

public class NoPhotoCategorySuggesterTests
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
    private static readonly byte[] RandomBytes = [1, 2, 3];

    [Fact]
    public void Given_Png_When_Suggesting_Then_ReturnsUnavailable()
    {
        var suggester = new NoPhotoCategorySuggester();

        var result = suggester.Suggest(PngBytes);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("PhotoCategory.Unavailable");
        result.Error.Message.Should().Be("The category cannot be suggested from a photo right now.");
    }

    [Fact]
    public void Given_AnyBytes_When_Suggesting_Then_ReturnsTheSameUnavailableError()
    {
        var suggester = new NoPhotoCategorySuggester();

        var result = suggester.Suggest(RandomBytes);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(NoPhotoCategorySuggester.Unavailable);
    }

    [Fact]
    public void Given_EmptyBytes_When_Suggesting_Then_ReturnsUnavailable()
    {
        var suggester = new NoPhotoCategorySuggester();

        var result = suggester.Suggest([]);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("PhotoCategory.Unavailable");
    }
}
