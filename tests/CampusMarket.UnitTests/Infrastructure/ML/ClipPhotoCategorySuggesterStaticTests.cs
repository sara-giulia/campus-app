using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Infrastructure.ML;

namespace CampusMarket.UnitTests.Infrastructure.ML;

// Only the two static helpers used by the registration code; the constructor loads a real ONNX session,
// which is covered by the evaluation tests in CampusMarket.ML.Tests (PhotoModelFact).
public sealed class ClipPhotoCategorySuggesterStaticTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"campusmarket-clip-static-{Guid.NewGuid():N}");

    public ClipPhotoCategorySuggesterStaticTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Given_MlOptions_When_ReadingPromptsPath_Then_CombinesBaseDirectoryAndPromptsFileName()
    {
        var options = new MlOptions { ModelsPath = _folder };

        var path = ClipPhotoCategorySuggester.PromptsPath(options);

        path.Should().EndWith(PhotoCategoryPrompts.FileName);
        path.Should().Contain(_folder);
    }

    [Fact]
    public void Given_NoModelFile_When_CheckingFilesExist_Then_ReturnsFalse()
    {
        var options = new PhotoCategoryOptions { ModelPath = _folder };
        var mlOptions = new MlOptions { ModelsPath = _folder };

        ClipPhotoCategorySuggester.FilesExist(options, mlOptions).Should().BeFalse();
    }

    [Fact]
    public void Given_ModelFileButNoPrompts_When_CheckingFilesExist_Then_ReturnsFalse()
    {
        var options = new PhotoCategoryOptions { ModelPath = _folder };
        var mlOptions = new MlOptions { ModelsPath = _folder };
        File.WriteAllBytes(Path.Combine(options.FullModelPath, ClipPhotoCategorySuggester.ModelFile), []);

        ClipPhotoCategorySuggester.FilesExist(options, mlOptions).Should().BeFalse();
    }

    [Fact]
    public void Given_ModelAndPromptsFiles_When_CheckingFilesExist_Then_ReturnsTrue()
    {
        var options = new PhotoCategoryOptions { ModelPath = _folder };
        var mlOptions = new MlOptions { ModelsPath = _folder };
        File.WriteAllBytes(Path.Combine(options.FullModelPath, ClipPhotoCategorySuggester.ModelFile), []);
        File.WriteAllBytes(ClipPhotoCategorySuggester.PromptsPath(mlOptions), []);

        ClipPhotoCategorySuggester.FilesExist(options, mlOptions).Should().BeTrue();
    }
}
