using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.ML;

namespace CampusMarket.UnitTests.Infrastructure.ML;

// Load is the only part that touches the disk: a JSON file in a new folder under the temp path, deleted in Dispose.
public sealed class PhotoCategoryPromptsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"campusmarket-prompts-{Guid.NewGuid():N}");

    public PhotoCategoryPromptsTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static readonly float[] ImageOne = [1f, 0f];
    private static readonly float[] ImageZero = [0f, 0f];
    private static readonly float[] HugeImage = [1000f, 0f];

    private static PhotoCategoryPrompts OnePromptPerCategory() => new()
    {
        Model = "test",
        Prompts =
        [
            new PromptVector(Category.Textbook, "a photo of a book.", [1f, 0f]),
            new PromptVector(Category.Notes, "a photo of notes.", [0f, 1f]),
            new PromptVector(Category.Electronics, "a photo of a laptop.", [-1f, 0f]),
            new PromptVector(Category.LabEquipment, "a photo of a lab coat.", [0f, -1f]),
            new PromptVector(Category.Other, "a photo of a chair.", [0.7071f, 0.7071f])
        ]
    };

    private static PhotoCategoryPrompts TwoElectronicsPromptsAndOneNotes() => new()
    {
        Model = "test",
        Prompts =
        [
            new PromptVector(Category.Electronics, "a photo of a laptop.", [1f, 0f]),
            new PromptVector(Category.Electronics, "a photo of a smartphone.", [0f, 1f]),
            new PromptVector(Category.Notes, "a photo of notes.", [1f, 1f])
        ]
    };

    private string WriteFile(string json)
    {
        var path = Path.Combine(_folder, PhotoCategoryPrompts.FileName);
        File.WriteAllText(path, json);
        return path;
    }

    [Fact]
    public void Given_ImageEqualToTheTextbookPrompt_When_Scoring_Then_TextbookIsCloseToOne()
    {
        var prompts = OnePromptPerCategory();

        var scores = prompts.Score(ImageOne);

        scores[Category.Textbook].Should().BeApproximately(1, 1e-9);
        scores[Category.Electronics].Should().BeApproximately(0, 1e-9);
    }

    [Fact]
    public void Given_OnePromptPerCategory_When_Scoring_Then_EveryCategoryIsAKeyAndTheSumIsOne()
    {
        var prompts = OnePromptPerCategory();

        var scores = prompts.Score(ImageOne);

        scores.Keys.Should().BeEquivalentTo(Enum.GetValues<Category>());
        scores.Values.Sum().Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void Given_TwoPromptsOfOneCategory_When_Scoring_Then_TheirProbabilitiesAreAdded()
    {
        var prompts = TwoElectronicsPromptsAndOneNotes();

        var scores = prompts.Score(ImageZero);

        scores[Category.Electronics].Should().BeApproximately(2.0 / 3, 1e-9);
        scores[Category.Notes].Should().BeApproximately(1.0 / 3, 1e-9);
    }

    [Fact]
    public void Given_CategoriesWithoutPrompt_When_Scoring_Then_TheyHaveZero()
    {
        var prompts = TwoElectronicsPromptsAndOneNotes();

        var scores = prompts.Score(ImageZero);

        scores[Category.Textbook].Should().Be(0);
        scores[Category.LabEquipment].Should().Be(0);
        scores[Category.Other].Should().Be(0);
    }

    [Fact]
    public void Given_PromptsAndAnImage_When_Scoring_Then_TheSumIsOne()
    {
        var prompts = TwoElectronicsPromptsAndOneNotes();

        var scores = prompts.Score(ImageOne);

        scores.Values.Sum().Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void Given_VeryLargeLogits_When_Scoring_Then_NoValueIsNaN()
    {
        var prompts = new PhotoCategoryPrompts
        {
            Model = "test",
            Prompts =
            [
                new PromptVector(Category.Textbook, "big", [1000f, 0f]),
                new PromptVector(Category.Notes, "small", [-1000f, 0f])
            ]
        };

        var scores = prompts.Score(HugeImage);

        scores.Values.Should().NotContain(double.NaN);
        scores[Category.Textbook].Should().Be(1);
        scores[Category.Notes].Should().Be(0);
    }

    [Fact]
    public void Given_JsonWithCamelCaseNamesAndCategoryAsText_When_Loading_Then_ReadsEveryField()
    {
        var path = WriteFile(
            """{"model":"clip-vit-b32","prompts":[{"category":"Electronics","text":"a photo of a laptop.","vector":[0.25,-0.5]}]}""");

        var prompts = PhotoCategoryPrompts.Load(path);

        prompts.Model.Should().Be("clip-vit-b32");
        prompts.Prompts.Should().ContainSingle();
        prompts.Prompts[0].Category.Should().Be(Category.Electronics);
        prompts.Prompts[0].Text.Should().Be("a photo of a laptop.");
        prompts.Prompts[0].Vector.Should().Equal(0.25f, -0.5f);
    }

    [Fact]
    public void Given_JsonWithPascalCaseNames_When_Loading_Then_ReadsEveryField()
    {
        var path = WriteFile(
            """{"Model":"m","Prompts":[{"Category":"LabEquipment","Text":"a photo of a lab coat.","Vector":[1]}]}""");

        var prompts = PhotoCategoryPrompts.Load(path);

        prompts.Model.Should().Be("m");
        prompts.Prompts[0].Category.Should().Be(Category.LabEquipment);
    }

    [Fact]
    public void Given_FileWithNull_When_Loading_Then_ThrowsInvalidOperationException()
    {
        var path = WriteFile("null");

        Action act = () => PhotoCategoryPrompts.Load(path);

        act.Should().Throw<InvalidOperationException>().WithMessage($"{path} is empty.");
    }
}
