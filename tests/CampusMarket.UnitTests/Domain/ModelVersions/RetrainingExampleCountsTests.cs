using CampusMarket.Api.Domain.ModelVersions;

namespace CampusMarket.UnitTests.Domain.ModelVersions;

public class RetrainingExampleCountsTests
{
    private static readonly MlModel[] BothModels = [MlModel.Category, MlModel.Spam];
    private static readonly MlModel[] OnlyCategory = [MlModel.Category];
    private static readonly MlModel[] OnlySpam = [MlModel.Spam];

    private static ModelFeedbackCounts CategoryCounts(bool trained = true, string? skipReason = null) =>
        new(30, 25, 24, 6, new Dictionary<string, int> { ["Notes"] = 10, ["Textbook"] = 20 }, trained, skipReason);

    private static ModelFeedbackCounts SpamCounts(bool trained = true, string? skipReason = null) =>
        new(28, 3, 22, 6, new Dictionary<string, int> { ["not spam"] = 16, ["spam"] = 12 }, trained, skipReason);

    private static RetrainingExampleCounts Counts(bool categoryTrained = true, bool spamTrained = true) =>
        new(CategoryCounts(categoryTrained), SpamCounts(spamTrained), 5);

    [Fact]
    public void Given_Counts_When_GettingForCategory_Then_ReturnsTheCategoryCounts()
    {
        var counts = Counts();

        var forModel = counts.For(MlModel.Category);

        forModel.Should().BeSameAs(counts.Category);
    }

    [Fact]
    public void Given_Counts_When_GettingForSpam_Then_ReturnsTheSpamCounts()
    {
        var counts = Counts();

        var forModel = counts.For(MlModel.Spam);

        forModel.Should().BeSameAs(counts.Spam);
    }

    [Fact]
    public void Given_UndefinedModel_When_GettingFor_Then_ThrowsArgumentOutOfRange()
    {
        var counts = Counts();

        Action act = () => counts.For((MlModel)99);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .Where(e => e.ParamName == "model")
            .WithMessage("Unknown model.*");
    }

    [Fact]
    public void Given_BothModelsTrained_When_GettingTrainedModels_Then_ReturnsBothInModelOrder()
    {
        var counts = Counts();

        var trained = counts.TrainedModels;

        trained.Should().Equal(BothModels);
    }

    [Fact]
    public void Given_SpamSkipped_When_GettingTrainedModels_Then_ReturnsOnlyCategory()
    {
        var counts = Counts(spamTrained: false);

        var trained = counts.TrainedModels;

        trained.Should().Equal(OnlyCategory);
    }

    [Fact]
    public void Given_CategorySkipped_When_GettingTrainedModels_Then_ReturnsOnlySpam()
    {
        var counts = Counts(categoryTrained: false);

        var trained = counts.TrainedModels;

        trained.Should().Equal(OnlySpam);
    }

    [Fact]
    public void Given_NoModelTrained_When_GettingTrainedModels_Then_ReturnsEmpty()
    {
        var counts = Counts(false, false);

        var trained = counts.TrainedModels;

        trained.Should().BeEmpty();
    }

    [Fact]
    public void Given_Counts_When_SerializingToJson_Then_WritesCamelCaseWithoutNullsAndWithoutTrainedModels()
    {
        var counts = new RetrainingExampleCounts(
            CategoryCounts(), SpamCounts(false, "Spam: 3 new examples since the last retraining, at least 20 needed."), 5);

        var json = counts.ToJson();

        json.Should().Be(
            "{\"category\":{\"total\":30,\"new\":25,\"train\":24,\"holdout\":6,\"perLabel\":{\"Notes\":10,\"Textbook\":20},\"trained\":true}," +
            "\"spam\":{\"total\":28,\"new\":3,\"train\":22,\"holdout\":6,\"perLabel\":{\"not spam\":16,\"spam\":12},\"trained\":false," +
            "\"skipReason\":\"Spam: 3 new examples since the last retraining, at least 20 needed.\"},\"feedbackWeight\":5}");
    }

    [Fact]
    public void Given_Counts_When_SerializingToJson_Then_TrainedModelsIsNotStored()
    {
        var counts = Counts();

        var json = counts.ToJson();

        json.Should().NotContain("trainedModels");
        json.Should().NotContain("TrainedModels");
    }

    [Fact]
    public void Given_Json_When_RoundTripping_Then_ReturnsTheSameCounts()
    {
        var counts = new RetrainingExampleCounts(CategoryCounts(), SpamCounts(false, "Spam: 1 'spam' examples."), 7);

        var parsed = RetrainingExampleCounts.FromJson(counts.ToJson());

        parsed.Should().BeEquivalentTo(counts);
        parsed!.Spam.SkipReason.Should().Be("Spam: 1 'spam' examples.");
        parsed.Category.SkipReason.Should().BeNull();
        parsed.TrainedModels.Should().Equal(OnlyCategory);
    }

    [Fact]
    public void Given_JsonWithATrainedModelsProperty_When_Parsing_Then_ItIsIgnoredAndDerivedFromTheCounts()
    {
        var json =
            "{\"category\":{\"total\":1,\"new\":1,\"train\":1,\"holdout\":0,\"perLabel\":{},\"trained\":false}," +
            "\"spam\":{\"total\":2,\"new\":2,\"train\":2,\"holdout\":0,\"perLabel\":{\"spam\":2},\"trained\":true}," +
            "\"feedbackWeight\":5,\"trainedModels\":[\"Category\"]}";

        var parsed = RetrainingExampleCounts.FromJson(json);

        parsed.Should().NotBeNull();
        parsed!.TrainedModels.Should().Equal(OnlySpam);
        parsed.FeedbackWeight.Should().Be(5);
        parsed.Spam.PerLabel["spam"].Should().Be(2);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_NoText_When_Parsing_Then_ReturnsNull(string? json)
    {
        var parsed = RetrainingExampleCounts.FromJson(json);

        parsed.Should().BeNull();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"category\":")]
    [InlineData("[1, 2]")]
    [InlineData("{\"category\":{\"total\":\"many\"}}")]
    public void Given_TextOfAnotherShape_When_Parsing_Then_ReturnsNull(string json)
    {
        var parsed = RetrainingExampleCounts.FromJson(json);

        parsed.Should().BeNull();
    }

    [Fact]
    public void Given_JsonNull_When_Parsing_Then_ReturnsNull()
    {
        var parsed = RetrainingExampleCounts.FromJson("null");

        parsed.Should().BeNull();
    }
}
