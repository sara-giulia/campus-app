using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Features.Admin.ModelCatalog.GetMlModels;
using CampusMarket.UnitTests.Fakes;

namespace CampusMarket.UnitTests.Features.Admin.ModelCatalog.GetMlModels;

public class GetMlModelsHandlerTests
{
    private static readonly DateTimeOffset TrainedAt = new(2026, 11, 20, 8, 15, 0, TimeSpan.Zero);
    private static readonly MlModelMetric[] NoMetrics = [];

    private static readonly string[] CatalogOrder =
    [
        "Category", "Spam", "MessageSpam", "PriceRegression", "SimilarListings", "PhotoCategory", "SemanticSearch"
    ];

    private static readonly string[] RetrainableKeys = ["Category", "Spam"];

    private static GetMlModelsHandler BuildHandler(FakeMlModelCatalog catalog) => new(catalog);

    private static MlModelStatus Model(string key, bool loaded = true) =>
        new(key, $"{key}.zip", loaded, false, "FastTree", TrainedAt, NoMetrics);

    // The seven models as MlModelCatalog lists them: Category and Spam retrainable, the two ONNX models without metadata.
    private static FakeMlModelCatalog SevenModels()
    {
        var catalog = new FakeMlModelCatalog();
        catalog.Models.AddRange(
        [
            new MlModelStatus(MlModelKeys.Category, "category-classification.zip", true, true, "SdcaMaximumEntropy", TrainedAt,
                [new MlModelMetric("macroF1", 0.91)]),
            new MlModelStatus(MlModelKeys.Spam, "spam-detection.zip", true, true, "FastTree", TrainedAt,
                [new MlModelMetric("auc", 0.98)]),
            new MlModelStatus(MlModelKeys.MessageSpam, "message-spam.zip", true, false, "FastTree", TrainedAt,
                [new MlModelMetric("auc", 0.97)]),
            new MlModelStatus(MlModelKeys.PriceRegression, "price-regression.zip", true, false, "FastForest", TrainedAt,
                [new MlModelMetric("mae", 42.5)]),
            new MlModelStatus(MlModelKeys.SimilarListings, "similar-listings.zip", false, false, "TfIdf", TrainedAt,
                [new MlModelMetric("precisionAt5", 0.6)]),
            new MlModelStatus(MlModelKeys.PhotoCategory, "photo-category/vision_model_int8.onnx", true, false, null, null, NoMetrics),
            new MlModelStatus(MlModelKeys.SemanticSearch, "semantic-search/model_q4.onnx", false, false, null, null, NoMetrics),
        ]);
        return catalog;
    }

    [Fact]
    public async Task Given_SevenModels_When_Handling_Then_ReturnsOneItemPerModelInTheCatalogOrder()
    {
        var catalog = SevenModels();
        var handler = BuildHandler(catalog);

        var result = await handler.HandleAsync(new GetMlModelsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Key).Should().Equal(CatalogOrder);
    }

    [Fact]
    public async Task Given_ModelsInAnotherOrder_When_Handling_Then_KeepsTheCatalogOrder()
    {
        var catalog = new FakeMlModelCatalog();
        catalog.Models.AddRange([Model(MlModelKeys.SemanticSearch), Model(MlModelKeys.Category), Model(MlModelKeys.PriceRegression)]);
        var handler = BuildHandler(catalog);

        var result = await handler.HandleAsync(new GetMlModelsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Key).Should().Equal(
            MlModelKeys.SemanticSearch, MlModelKeys.Category, MlModelKeys.PriceRegression);
    }

    [Fact]
    public async Task Given_SevenModels_When_Handling_Then_OnlyCategoryAndSpamAreRetrainable()
    {
        var catalog = SevenModels();
        var handler = BuildHandler(catalog);

        var result = await handler.HandleAsync(new GetMlModelsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Where(i => i.Retrainable).Select(i => i.Key).Should().Equal(RetrainableKeys);
    }

    [Fact]
    public async Task Given_ModelWithMetadata_When_Handling_Then_MapsEveryField()
    {
        var catalog = new FakeMlModelCatalog();
        catalog.Models.Add(new MlModelStatus(MlModelKeys.Category, "category-classification.zip", true, true,
            "SdcaMaximumEntropy", TrainedAt,
            [new MlModelMetric("macroF1", 0.91), new MlModelMetric("macroAccuracy", 0.88), new MlModelMetric("accuracyAtMinConfidence", 0.95)]));
        var handler = BuildHandler(catalog);

        var result = await handler.HandleAsync(new GetMlModelsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Key.Should().Be("Category");
        item.File.Should().Be("category-classification.zip");
        item.Loaded.Should().BeTrue();
        item.Retrainable.Should().BeTrue();
        item.Algorithm.Should().Be("SdcaMaximumEntropy");
        item.TrainedAt.Should().Be(TrainedAt);
        item.Metrics.Should().Equal(
            new MlModelMetricItem("macroF1", 0.91),
            new MlModelMetricItem("macroAccuracy", 0.88),
            new MlModelMetricItem("accuracyAtMinConfidence", 0.95));
    }

    [Fact]
    public async Task Given_LoadedModel_When_Handling_Then_LoadedIsTrue()
    {
        var catalog = new FakeMlModelCatalog();
        catalog.Models.Add(Model(MlModelKeys.MessageSpam, loaded: true));
        var handler = BuildHandler(catalog);

        var result = await handler.HandleAsync(new GetMlModelsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Loaded.Should().BeTrue();
    }

    [Fact]
    public async Task Given_ModelNotLoaded_When_Handling_Then_ItIsStillListedWithLoadedFalse()
    {
        var catalog = new FakeMlModelCatalog();
        catalog.Models.Add(Model(MlModelKeys.SimilarListings, loaded: false));
        var handler = BuildHandler(catalog);

        var result = await handler.HandleAsync(new GetMlModelsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Key.Should().Be("SimilarListings");
        item.Loaded.Should().BeFalse();
    }

    [Fact]
    public async Task Given_ModelWithoutMetadata_When_Handling_Then_AlgorithmAndTrainedAtAreNullAndMetricsEmpty()
    {
        var catalog = new FakeMlModelCatalog();
        catalog.Models.Add(new MlModelStatus(MlModelKeys.PhotoCategory, "photo-category/vision_model_int8.onnx",
            true, false, null, null, NoMetrics));
        var handler = BuildHandler(catalog);

        var result = await handler.HandleAsync(new GetMlModelsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.File.Should().Be("photo-category/vision_model_int8.onnx");
        item.Algorithm.Should().BeNull();
        item.TrainedAt.Should().BeNull();
        item.Metrics.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoModels_When_Handling_Then_ReturnsEmptyItems()
    {
        var catalog = new FakeMlModelCatalog();
        var handler = BuildHandler(catalog);

        var result = await handler.HandleAsync(new GetMlModelsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_Catalog_When_Handling_Then_AsksItOnceWithTheTokenAndLeavesItUnchanged()
    {
        var catalog = SevenModels();
        var before = catalog.Models.ToList();
        var handler = BuildHandler(catalog);
        using var source = new CancellationTokenSource();

        await handler.HandleAsync(new GetMlModelsQuery(), source.Token);

        catalog.CallCount.Should().Be(1);
        catalog.LastToken.Should().Be(source.Token);
        catalog.Models.Should().Equal(before);
    }
}
