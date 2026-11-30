using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Domain.ModelVersions;

public class MlModelsTests
{
    [Theory]
    [InlineData("Category", MlModel.Category)]
    [InlineData("category", MlModel.Category)]
    [InlineData("Spam", MlModel.Spam)]
    [InlineData("  SPAM  ", MlModel.Spam)]
    public void Given_ModelName_When_Parsing_Then_ReturnsTheModel(string value, MlModel expected)
    {
        var model = MlModels.Parse(value);

        model.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("Category,Spam")]
    [InlineData("Price")]
    [InlineData("Spa")]
    public void Given_NotAModelName_When_Parsing_Then_ReturnsNull(string? value)
    {
        var model = MlModels.Parse(value);

        model.Should().BeNull();
    }
}
