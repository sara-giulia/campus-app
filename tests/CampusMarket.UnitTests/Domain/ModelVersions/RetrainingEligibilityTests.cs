using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.TrainingExamples;

namespace CampusMarket.UnitTests.Domain.ModelVersions;

public class RetrainingEligibilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid SellerId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid RunId = new("33333333-3333-3333-3333-333333333333");
    private static readonly string Sha = new('a', 64);
    private static readonly string[] NoReasons = [];
    private static readonly string[] OneReason = ["V.auc 0.900 < 0.950 (the minimum)"];
    private static readonly RetrainingMinimums Minimums = new(MinNewExamples: 3, MinSpamPerLabel: 2, MinCategoryExamples: 4);
    private static readonly string[] SpamLabelsInOrder = ["not spam", "spam"];
    private static readonly string[] CategoryLabelsInOrder = ["Electronics", "Notes", "Textbook"];

    private static Listing BuildListing(Category category = Category.Textbook) =>
        Listing.Create(new Listing.NewListing(SellerId, "Algebra book", category, Condition.Good, 25m, Now, "Second edition")).Value;

    private static TrainingExample Spam(bool isSpam, DateTimeOffset createdAt) =>
        TrainingExample.ForSpamDecision(BuildListing(), isSpam, AdminId, createdAt).Value;

    private static TrainingExample CategoryExample(Category chosen, DateTimeOffset createdAt) =>
        TrainingExample.ForCategoryChoice(BuildListing(chosen), "Other", SellerId, createdAt).Value;

    private static ModelVersion BuiltIn(DateTimeOffset createdAt, MlModel model = MlModel.Category) =>
        ModelVersion.CreateBuiltIn(model, 1, Sha, createdAt).Value;

    private static ModelVersion Trained(DateTimeOffset createdAt, string[] reasons, MlModel model = MlModel.Category) =>
        ModelVersion.CreateTrained(
            new TrainedModel(model, 2, RunId, AdminId, createdAt, "SdcaMaximumEntropy", ModelSettings.None, null,
                100, 5, Sha, Sha),
            reasons).Value;

    private static ModelExampleCount CountOf(MlModel model, int total, int @new, params (string Label, int Count)[] perLabel) =>
        new(model, total, @new, null, perLabel.ToDictionary(p => p.Label, p => p.Count, StringComparer.Ordinal));

    // ---------- ModelOf ----------

    [Theory]
    [InlineData(TrainingExampleKind.Category, MlModel.Category)]
    [InlineData(TrainingExampleKind.Spam, MlModel.Spam)]
    public void Given_ExampleKind_When_GettingModel_Then_ReturnsTheModelItTrains(TrainingExampleKind kind, MlModel expected)
    {
        var model = RetrainingEligibility.ModelOf(kind);

        model.Should().Be(expected);
    }

    [Fact]
    public void Given_UndefinedKind_When_GettingModel_Then_ThrowsArgumentOutOfRange()
    {
        Action act = () => RetrainingEligibility.ModelOf((TrainingExampleKind)99);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .Where(e => e.ParamName == "kind")
            .WithMessage("Unknown example kind.*");
    }

    // ---------- LastTrainedAt ----------

    [Fact]
    public void Given_NoVersions_When_GettingLastTrainedAt_Then_ReturnsNull()
    {
        var lastTrainedAt = RetrainingEligibility.LastTrainedAt([]);

        lastTrainedAt.Should().BeNull();
    }

    [Fact]
    public void Given_OnlyBuiltInVersions_When_GettingLastTrainedAt_Then_ReturnsNull()
    {
        var versions = new[] { BuiltIn(Now), BuiltIn(Now.AddDays(1)) };

        var lastTrainedAt = RetrainingEligibility.LastTrainedAt(versions);

        lastTrainedAt.Should().BeNull();
    }

    [Fact]
    public void Given_AcceptedAndRejectedVersions_When_GettingLastTrainedAt_Then_ReturnsTheNewestRetrainedOne()
    {
        var versions = new[]
        {
            Trained(Now.AddDays(1), NoReasons),
            Trained(Now.AddDays(3), OneReason),
            Trained(Now.AddDays(2), NoReasons)
        };

        var lastTrainedAt = RetrainingEligibility.LastTrainedAt(versions);

        lastTrainedAt.Should().Be(Now.AddDays(3));
    }

    [Fact]
    public void Given_BuiltInNewerThanTrainedVersion_When_GettingLastTrainedAt_Then_IgnoresTheBuiltIn()
    {
        var versions = new[] { Trained(Now.AddDays(1), NoReasons), BuiltIn(Now.AddDays(5)) };

        var lastTrainedAt = RetrainingEligibility.LastTrainedAt(versions);

        lastTrainedAt.Should().Be(Now.AddDays(1));
    }

    // ---------- ChangedAt ----------

    [Fact]
    public void Given_ExampleNeverRelabelled_When_GettingChangedAt_Then_ReturnsCreatedAt()
    {
        var example = Spam(true, Now);

        var changedAt = RetrainingEligibility.ChangedAt(example);

        changedAt.Should().Be(Now);
    }

    [Fact]
    public void Given_RelabelledExample_When_GettingChangedAt_Then_ReturnsUpdatedAt()
    {
        var listing = BuildListing();
        var example = TrainingExample.ForSpamDecision(listing, true, AdminId, Now).Value;
        example.RelabelSpam(listing, false, AdminId, Now.AddDays(2));

        var changedAt = RetrainingEligibility.ChangedAt(example);

        changedAt.Should().Be(Now.AddDays(2));
    }

    // ---------- Count ----------

    [Fact]
    public void Given_NeverRetrained_When_Counting_Then_EveryExampleOfTheModelIsNew()
    {
        var examples = new[] { Spam(true, Now), Spam(false, Now), CategoryExample(Category.Notes, Now) };

        var count = RetrainingEligibility.Count(MlModel.Spam, examples, null);

        count.Model.Should().Be(MlModel.Spam);
        count.Total.Should().Be(2);
        count.New.Should().Be(2);
        count.Since.Should().BeNull();
    }

    [Fact]
    public void Given_ExamplesOfBothKinds_When_CountingCategory_Then_OnlyCategoryExamplesCount()
    {
        var examples = new[] { Spam(true, Now), CategoryExample(Category.Notes, Now), CategoryExample(Category.Notes, Now) };

        var count = RetrainingEligibility.Count(MlModel.Category, examples, null);

        count.Model.Should().Be(MlModel.Category);
        count.Total.Should().Be(2);
        count.New.Should().Be(2);
        count.PerLabel.Should().Equal(new Dictionary<string, int> { ["Notes"] = 2 });
    }

    [Fact]
    public void Given_LastTrainedAt_When_Counting_Then_OnlyExamplesChangedAfterItAreNewAndSinceIsKept()
    {
        var lastTrainedAt = Now.AddDays(1);
        var examples = new[]
        {
            Spam(true, Now),
            Spam(true, lastTrainedAt),
            Spam(false, lastTrainedAt.AddSeconds(1)),
            Spam(false, Now.AddDays(5))
        };

        var count = RetrainingEligibility.Count(MlModel.Spam, examples, lastTrainedAt);

        count.Total.Should().Be(4);
        count.New.Should().Be(2);
        count.Since.Should().Be(lastTrainedAt);
    }

    [Fact]
    public void Given_ExampleCreatedBeforeButRelabelledAfterLastTraining_When_Counting_Then_ItIsNew()
    {
        var lastTrainedAt = Now.AddDays(1);
        var listing = BuildListing();
        var relabelled = TrainingExample.ForSpamDecision(listing, true, AdminId, Now).Value;
        relabelled.RelabelSpam(listing, false, AdminId, Now.AddDays(2));

        var count = RetrainingEligibility.Count(MlModel.Spam, [relabelled], lastTrainedAt);

        count.New.Should().Be(1);
        count.PerLabel.Should().Equal(new Dictionary<string, int> { ["not spam"] = 1 });
    }

    [Fact]
    public void Given_SpamLabels_When_Counting_Then_PerLabelIsCountedAndOrderedOrdinal()
    {
        var examples = new[] { Spam(true, Now), Spam(false, Now), Spam(true, Now) };

        var count = RetrainingEligibility.Count(MlModel.Spam, examples, null);

        count.PerLabel.Keys.Should().Equal(SpamLabelsInOrder);
        count.PerLabel["spam"].Should().Be(2);
        count.PerLabel["not spam"].Should().Be(1);
    }

    [Fact]
    public void Given_CategoryLabelsSeededOutOfOrder_When_Counting_Then_PerLabelKeysAreOrdered()
    {
        var examples = new[]
        {
            CategoryExample(Category.Textbook, Now),
            CategoryExample(Category.Electronics, Now),
            CategoryExample(Category.Notes, Now),
            CategoryExample(Category.Textbook, Now)
        };

        var count = RetrainingEligibility.Count(MlModel.Category, examples, null);

        count.PerLabel.Keys.Should().Equal(CategoryLabelsInOrder);
        count.PerLabel["Textbook"].Should().Be(2);
    }

    [Fact]
    public void Given_NoExamplesOfTheModel_When_Counting_Then_EverythingIsZero()
    {
        var count = RetrainingEligibility.Count(MlModel.Category, [Spam(true, Now)], Now);

        count.Total.Should().Be(0);
        count.New.Should().Be(0);
        count.PerLabel.Should().BeEmpty();
    }

    // ---------- ProblemsOf ----------

    [Fact]
    public void Given_SpamWithEnoughOfEverything_When_GettingProblems_Then_ReturnsEmpty()
    {
        var count = CountOf(MlModel.Spam, 4, 3, ("not spam", 2), ("spam", 2));

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().BeEmpty();
    }

    [Fact]
    public void Given_OneNewExampleTooFew_When_GettingProblemsOfSpam_Then_ReturnsTheNewExamplesProblem()
    {
        var count = CountOf(MlModel.Spam, 4, 2, ("not spam", 2), ("spam", 2));

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().Equal("Spam: 2 new examples since the last retraining, at least 3 needed.");
    }

    [Fact]
    public void Given_TooFewSpamExamples_When_GettingProblemsOfSpam_Then_ReturnsTheSpamLabelProblem()
    {
        var count = CountOf(MlModel.Spam, 4, 3, ("not spam", 3), ("spam", 1));

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().Equal("Spam: 1 'spam' examples, at least 2 needed.");
    }

    [Fact]
    public void Given_TooFewNotSpamExamples_When_GettingProblemsOfSpam_Then_ReturnsTheNotSpamLabelProblem()
    {
        var count = CountOf(MlModel.Spam, 4, 3, ("not spam", 1), ("spam", 3));

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().Equal("Spam: 1 'not spam' examples, at least 2 needed.");
    }

    [Fact]
    public void Given_NoSpamExamplesAtAll_When_GettingProblemsOfSpam_Then_ReturnsEveryProblemInOrder()
    {
        var count = CountOf(MlModel.Spam, 0, 0);

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().Equal(
            "Spam: 0 new examples since the last retraining, at least 3 needed.",
            "Spam: 0 'spam' examples, at least 2 needed.",
            "Spam: 0 'not spam' examples, at least 2 needed.");
    }

    [Fact]
    public void Given_SpamWithManyCategoryLikeLabels_When_GettingProblems_Then_OnlyTheTwoSpamLabelsCount()
    {
        var count = CountOf(MlModel.Spam, 10, 10, ("not spam", 2), ("spam", 2), ("other", 0));

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().BeEmpty();
    }

    [Fact]
    public void Given_CategoryWithEnoughExamples_When_GettingProblems_Then_ReturnsEmpty()
    {
        var count = CountOf(MlModel.Category, 4, 3, ("Notes", 4));

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().BeEmpty();
    }

    [Fact]
    public void Given_CategoryWithOneExampleTooFew_When_GettingProblems_Then_ReturnsTheTotalProblem()
    {
        var count = CountOf(MlModel.Category, 3, 3, ("Notes", 3));

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().Equal("Category: 3 examples, at least 4 needed.");
    }

    [Fact]
    public void Given_CategoryWithTooFewNewAndTotal_When_GettingProblems_Then_ReturnsBothInOrder()
    {
        var count = CountOf(MlModel.Category, 2, 1, ("Notes", 2));

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().Equal(
            "Category: 1 new examples since the last retraining, at least 3 needed.",
            "Category: 2 examples, at least 4 needed.");
    }

    [Fact]
    public void Given_CategoryWithFewLabels_When_GettingProblems_Then_TheSpamLabelRulesDoNotApply()
    {
        var count = CountOf(MlModel.Category, 4, 3);

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().BeEmpty();
    }

    [Fact]
    public void Given_UndefinedModel_When_GettingProblems_Then_OnlyTheNewExamplesRuleApplies()
    {
        var count = CountOf((MlModel)99, 0, 0);

        var problems = RetrainingEligibility.ProblemsOf(count, Minimums);

        problems.Should().Equal("99: 0 new examples since the last retraining, at least 3 needed.");
    }

    [Fact]
    public void Given_ZeroMinimums_When_GettingProblems_Then_NothingIsMissing()
    {
        var count = CountOf(MlModel.Spam, 0, 0);

        var problems = RetrainingEligibility.ProblemsOf(count, new RetrainingMinimums(0, 0, 0));

        problems.Should().BeEmpty();
    }

    // ---------- Problems ----------

    [Fact]
    public void Given_CountsOfBothModelsInReverseOrder_When_GettingProblems_Then_CategoryProblemsComeFirst()
    {
        var counts = new[] { CountOf(MlModel.Spam, 4, 2, ("not spam", 2), ("spam", 2)), CountOf(MlModel.Category, 3, 3) };

        var problems = RetrainingEligibility.Problems(counts, Minimums);

        problems.Should().Equal(
            "Category: 3 examples, at least 4 needed.",
            "Spam: 2 new examples since the last retraining, at least 3 needed.");
    }

    [Fact]
    public void Given_EveryModelHasEnough_When_GettingProblems_Then_ReturnsEmpty()
    {
        var counts = new[] { CountOf(MlModel.Category, 4, 3), CountOf(MlModel.Spam, 4, 3, ("not spam", 2), ("spam", 2)) };

        var problems = RetrainingEligibility.Problems(counts, Minimums);

        problems.Should().BeEmpty();
    }

    [Fact]
    public void Given_NoCounts_When_GettingProblems_Then_ReturnsEmpty()
    {
        var problems = RetrainingEligibility.Problems([], Minimums);

        problems.Should().BeEmpty();
    }
}
