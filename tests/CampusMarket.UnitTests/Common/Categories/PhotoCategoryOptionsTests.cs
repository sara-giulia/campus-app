using CampusMarket.Api.Common.Categories;

namespace CampusMarket.UnitTests.Common.Categories;

public class PhotoCategoryOptionsTests
{
    [Fact]
    public void Given_Constant_When_ReadingSectionName_Then_IsMlPhotoCategory()
    {
        var name = PhotoCategoryOptions.SectionName;

        name.Should().Be("Ml:PhotoCategory");
    }

    [Fact]
    public void Given_NewOptions_When_Reading_Then_HasTheDefaults()
    {
        var options = new PhotoCategoryOptions();

        options.Enabled.Should().BeTrue();
        options.ModelPath.Should().Be(Path.Combine("ml-models", "photo-category"));
        options.Threads.Should().Be(1);
        options.MinConfidence.Should().Be(0.6);
    }

    [Fact]
    public void Given_DefaultModelPath_When_ReadingFullModelPath_Then_IsUnderTheBaseDirectory()
    {
        var options = new PhotoCategoryOptions();

        var path = options.FullModelPath;

        path.Should().Be(Path.Combine(AppContext.BaseDirectory, "ml-models", "photo-category"));
    }

    [Fact]
    public void Given_OtherModelPath_When_ReadingFullModelPath_Then_UsesIt()
    {
        var options = new PhotoCategoryOptions { ModelPath = "models" };

        var path = options.FullModelPath;

        path.Should().Be(Path.Combine(AppContext.BaseDirectory, "models"));
    }
}
