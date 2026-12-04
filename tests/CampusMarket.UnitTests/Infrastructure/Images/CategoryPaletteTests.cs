using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.Images;

namespace CampusMarket.UnitTests.Infrastructure.Images;

public class CategoryPaletteTests
{
    [Theory]
    [InlineData(Category.Textbook, "#fde7e1", "#c9361f")]
    [InlineData(Category.Notes, "#fff4d6", "#b7791f")]
    [InlineData(Category.Electronics, "#e3ecfb", "#2f5fb3")]
    [InlineData(Category.LabEquipment, "#e2f4ec", "#1f7a55")]
    [InlineData(Category.Other, "#efe9f7", "#6b46c1")]
    public void Given_Category_When_AskingForColors_Then_ReturnsPerCategoryBackgroundAndAccent(
        Category category, string expectedBackground, string expectedAccent)
    {
        var (background, accent) = CategoryPalette.ColorsFor(category);

        background.Should().Be(expectedBackground);
        accent.Should().Be(expectedAccent);
    }

    [Fact]
    public void Given_UnknownCategoryValue_When_AskingForColors_Then_FallsBackToOtherColors()
    {
        var (background, accent) = CategoryPalette.ColorsFor((Category)999);

        background.Should().Be("#efe9f7");
        accent.Should().Be("#6b46c1");
    }
}
