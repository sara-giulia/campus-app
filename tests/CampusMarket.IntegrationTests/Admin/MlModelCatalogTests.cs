using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.ModelCatalog.GetMlModels;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using static CampusMarket.IntegrationTests.Infrastructure.TestHelpers;

namespace CampusMarket.IntegrationTests.Admin;

// MlModelCatalog through GET /api/v1/admin/ml/models, on a copy of the API whose Ml:ModelsPath is a temp folder of
// this test: the test decides which .zip and .json files are there and what the .json files contain. The copy starts
// at CreateClient (Arrange), so ModelVersionStartup has loaded Category and Spam before the request.
public sealed class MlModelCatalogTests : IntegrationTestBase, IDisposable
{
    private const string Url = "/api/v1/admin/ml/models";
    private const string CatalogLog = "CampusMarket.Api.Infrastructure.ML.MlModelCatalog";

    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly string[] AllZips =
        ["category-classification.zip", "spam-detection.zip", "message-spam.zip", "price-regression.zip", "similar-listings.zip"];

    private static readonly string[] VersionedZips = ["category-classification.zip", "spam-detection.zip"];

    private static readonly string[] SpamZipOnly = ["spam-detection.zip"];

    private readonly CapturingLoggerProvider _logs = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"campusmarket-ml-catalog-{Guid.NewGuid():N}");

    private string ModelsFolder => Path.Combine(_root, "models");

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    // The models folder of the copy, with these shipped .zip files (the same bytes as ml-models) and no .json.
    private void CreateModelsFolder(string[] zips)
    {
        Directory.CreateDirectory(ModelsFolder);
        foreach (var zip in zips)
            File.Copy(Path.Combine(AppContext.BaseDirectory, "ml-models", zip), Path.Combine(ModelsFolder, zip));
    }

    private void WriteMetadata(string file, string content) => File.WriteAllText(Path.Combine(ModelsFolder, file), content);

    private WebApplicationFactory<Program> CatalogApi(Action<IServiceCollection>? services = null, params (string Key, string Value)[] settings) =>
        Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Ml:ModelsPath", ModelsFolder);
            foreach (var (key, value) in settings)
                builder.UseSetting(key, value);
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
            if (services is not null)
                builder.ConfigureTestServices(services);
        });

    private static async Task<IReadOnlyList<MlModelItem>> ReadModelsAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetMlModelsResponse>(Json);
        body!.Items.Should().HaveCount(7);
        return body.Items;
    }

    private static MlModelItem Model(IReadOnlyList<MlModelItem> items, string key) => items.Single(m => m.Key == key);

    private static void ShouldHaveNoMetadata(MlModelItem item)
    {
        item.Algorithm.Should().BeNull();
        item.TrainedAt.Should().BeNull();
        item.Metrics.Should().BeEmpty();
    }

    private List<CapturingLoggerProvider.Entry> CatalogWarnings() =>
        _logs.Entries.Where(e => e.Category == CatalogLog && e.Level == LogLevel.Warning).ToList();

    private async Task AssertNoAuditEntryAsync() =>
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);

    // ListingIndexService and ListingPhotoIndexService would build the real embedders at start (they ask for
    // ITextEmbedder and IImageEmbedder): with the placeholder files of these tests the CLIP and Gemma
    // constructors would fail, so the copy runs without either hosted service.
    private static void WithoutListingIndexService(IServiceCollection services)
    {
        services.Remove(services.Single(d =>
            d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(ListingIndexService)));
        services.Remove(services.Single(d =>
            d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(ListingPhotoIndexService)));
    }

    [Fact]
    public async Task Given_NoMetadataFilesAndMissingZips_When_GettingMlModels_Then_EmptyMetadataAndNotLoadedWithoutError()
    {
        // Arrange: only the two versioned models are in the folder, and no .json at all.
        CreateModelsFolder(VersionedZips);
        await using var api = CatalogApi();
        using var client = LoggedInClient(api, AdminId, "Admin");

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var items = await ReadModelsAsync(response);
        items.Should().AllSatisfy(ShouldHaveNoMetadata);
        items.Select(m => m.Loaded).Should().Equal(true, true, false, false, false, false, false);
        items.Select(m => m.Retrainable).Should().Equal(true, true, false, false, false, false, false);
        // A missing metadata file is not an error: nothing is logged for it.
        CatalogWarnings().Should().BeEmpty();
        await AssertNoAuditEntryAsync();
    }

    [Fact]
    public async Task Given_MetadataFilesThatCannotBeRead_When_GettingMlModels_Then_EmptyMetadataAndAWarningPerFile()
    {
        // Arrange: not JSON, a JSON array instead of an object, and a file another process holds open.
        CreateModelsFolder(AllZips);
        WriteMetadata("category-classification.json", "{ \"algorithm\": \"SDCA\", ");
        WriteMetadata("spam-detection.json", "[1, 2, 3]");
        WriteMetadata("message-spam.json", """{ "algorithm": "SDCA logistic regression" }""");
        await using var api = CatalogApi();
        using var client = LoggedInClient(api, AdminId, "Admin");
        using var locked = new FileStream(
            Path.Combine(ModelsFolder, "message-spam.json"), FileMode.Open, FileAccess.Read, FileShare.None);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var items = await ReadModelsAsync(response);
        items.Should().AllSatisfy(ShouldHaveNoMetadata);
        // The models themselves are unaffected.
        items.Select(m => m.Loaded).Should().Equal(true, true, true, true, true, false, false);

        var warnings = CatalogWarnings();
        warnings.Should().HaveCount(2);
        warnings[0].Message.Should().Be(
            "The ML metadata file category-classification.json could not be read; its model is shown without metadata.");
        warnings[0].Exception.Should().BeAssignableTo<JsonException>();
        warnings[1].Message.Should().Be(
            "The ML metadata file message-spam.json could not be read; its model is shown without metadata.");
        warnings[1].Exception.Should().BeAssignableTo<IOException>();
        await AssertNoAuditEntryAsync();
    }

    [Fact]
    public async Task Given_MetadataWithMissingAndWrongFields_When_GettingMlModels_Then_OnlyTheValidFieldsAreShownInTheFixedOrder()
    {
        // Arrange
        CreateModelsFolder(AllZips);
        // Every field there, but the metrics in another order, one more metric, and a date without an offset (UTC).
        WriteMetadata("category-classification.json", """
            { "algorithm": "SDCA maximum entropy", "trainedAt": "2026-11-21T12:41:49",
              "testMetrics": { "accuracyAtMinConfidence": 0.91, "logLoss": 0.47, "macroAccuracy": 0.85, "macroF1": 0.86 } }
            """);
        // Some metrics missing or not numbers; a date with an offset.
        WriteMetadata("spam-detection.json", """
            { "algorithm": "SDCA logistic regression", "trainedAt": "2026-11-24T16:18:07+02:00",
              "testMetrics": { "auc": 0.99, "precision": "1.0", "recall": 0.7 } }
            """);
        // No testMetrics, no trainedAt.
        WriteMetadata("message-spam.json", """{ "algorithm": "SDCA logistic regression" }""");
        // Every field of the wrong type.
        WriteMetadata("price-regression.json", """{ "algorithm": 5, "trainedAt": 20261125, "testMetrics": [267.4, 76.3, 0.48] }""");
        // A date that is not a date, a metric that is null and one too large for a double.
        WriteMetadata("similar-listings.json", """
            { "trainedAt": "last week", "testMetrics": { "precisionAt5": null, "randomPrecisionAt5": 1e400 } }
            """);
        await using var api = CatalogApi();
        using var client = LoggedInClient(api, AdminId, "Admin");

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var items = await ReadModelsAsync(response);

        var category = Model(items, "Category");
        category.Algorithm.Should().Be("SDCA maximum entropy");
        category.TrainedAt.Should().Be(new DateTimeOffset(2026, 11, 21, 12, 41, 49, TimeSpan.Zero));
        category.Metrics.Should().Equal(
            new MlModelMetricItem("macroF1", 0.86),
            new MlModelMetricItem("macroAccuracy", 0.85),
            new MlModelMetricItem("accuracyAtMinConfidence", 0.91));

        var spam = Model(items, "Spam");
        spam.Algorithm.Should().Be("SDCA logistic regression");
        spam.TrainedAt.Should().Be(new DateTimeOffset(2026, 11, 24, 14, 18, 7, TimeSpan.Zero));
        spam.Metrics.Should().Equal(new MlModelMetricItem("auc", 0.99));

        var messageSpam = Model(items, "MessageSpam");
        messageSpam.Algorithm.Should().Be("SDCA logistic regression");
        messageSpam.TrainedAt.Should().BeNull();
        messageSpam.Metrics.Should().BeEmpty();

        ShouldHaveNoMetadata(Model(items, "PriceRegression"));
        ShouldHaveNoMetadata(Model(items, "SimilarListings"));
        items.Select(m => m.Loaded).Should().Equal(true, true, true, true, true, false, false);
        // Fields of the wrong type are not read errors.
        CatalogWarnings().Should().BeEmpty();
        await AssertNoAuditEntryAsync();
    }

    [Fact]
    public async Task Given_ActiveVersionsThatDifferFromTheFiles_When_GettingMlModels_Then_LoadedFollowsTheRegistry()
    {
        // Arrange: Category's shipped .zip is not in the folder, but its active v1 is loaded from its stored artifact;
        // Spam's .zip is there, but its active v1 has no stored model, so the registry cannot load it.
        CreateModelsFolder(SpamZipOnly);
        var content = TestModelVersions.ShippedBytes(MlModel.Category);
        var categoryV1 = TestModelVersions.Accepted(MlModel.Category, 1, content, ModelSettings.None);
        var spamV1 = TestModelVersions.Accepted(MlModel.Spam, 1, TestModelVersions.ShippedBytes(MlModel.Spam), ModelSettings.None);
        await SeedAsync(categoryV1, TestModelVersions.ArtifactOf(categoryV1, content), spamV1);
        await QueryDbAsync(db => db.Database.ExecuteSqlRawAsync("""UPDATE "ModelVersions" SET "IsActive" = false"""));
        await QueryDbAsync(db => db.Database.ExecuteSqlRawAsync("""UPDATE "ModelVersions" SET "IsActive" = true WHERE "Version" = 1"""));
        await using var api = CatalogApi();
        using var client = LoggedInClient(api, AdminId, "Admin");

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var items = await ReadModelsAsync(response);
        var registry = api.Services.GetRequiredService<IActiveModels>();
        registry.ActiveVersionId(MlModel.Category).Should().Be(categoryV1.Id);
        registry.ActiveVersionId(MlModel.Spam).Should().BeNull();
        Model(items, "Category").Loaded.Should().BeTrue();
        Model(items, "Spam").Loaded.Should().BeFalse();
        Model(items, "Category").Retrainable.Should().BeTrue();
        Model(items, "Spam").Retrainable.Should().BeTrue();

        var active = await QueryDbAsync(db => db.Set<ModelVersion>().AsNoTracking().Where(v => v.IsActive).Select(v => v.Id).ToListAsync());
        active.Should().BeEquivalentTo(new[] { categoryV1.Id, spamV1.Id });
        await AssertNoAuditEntryAsync();
    }

    [Fact]
    public async Task Given_FakeOnnxServices_When_GettingMlModels_Then_TheOnnxModelsAreNotLoaded()
    {
        // Arrange: the fakes the other tests use replace the do-nothing services; they are not CLIP or Gemma.
        CreateModelsFolder(AllZips);
        await using var api = CatalogApi(services =>
        {
            services.RemoveAll<IPhotoCategorySuggester>();
            services.AddSingleton<IPhotoCategorySuggester, FakePhotoCategorySuggester>();
            services.AddSingleton<ITextEmbedder>(new FakeTextEmbedder());
            WithoutListingIndexService(services);
        });
        using var client = LoggedInClient(api, AdminId, "Admin");

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var items = await ReadModelsAsync(response);
        Model(items, "PhotoCategory").Loaded.Should().BeFalse();
        Model(items, "SemanticSearch").Loaded.Should().BeFalse();
        api.Services.GetServices<RegisteredOnnxModel>().Should().BeEmpty();
        await AssertNoAuditEntryAsync();
    }

    [Fact]
    public async Task Given_RealOnnxServicesRegistered_When_GettingMlModels_Then_TheOnnxModelsAreLoadedWithoutBeingBuilt()
    {
        // Arrange: CLIP and Gemma switched on, with empty placeholder files where their models go, so the real
        // services are registered (and their markers added). The files cannot be loaded: if the catalog built
        // either service to answer, the constructor would throw and the request would fail.
        CreateModelsFolder(AllZips);
        var photoFolder = Directory.CreateDirectory(Path.Combine(_root, "photo-category")).FullName;
        File.WriteAllBytes(Path.Combine(photoFolder, ClipPhotoCategorySuggester.ModelFile), []);
        // CLIP also needs its prompts next to the models (Ml:ModelsPath).
        File.Copy(Path.Combine(AppContext.BaseDirectory, "ml-models", "photo-category-prompts.json"),
            Path.Combine(ModelsFolder, "photo-category-prompts.json"));
        var searchFolder = Directory.CreateDirectory(Path.Combine(_root, "semantic-search")).FullName;
        foreach (var file in GemmaTextEmbedder.Files)
            File.WriteAllBytes(Path.Combine(searchFolder, file), []);

        await using var api = CatalogApi(WithoutListingIndexService,
            ("Ml:PhotoCategory:Enabled", "true"),
            ("Ml:PhotoCategory:ModelPath", photoFolder),
            ("SemanticSearch:Enabled", "true"),
            ("SemanticSearch:ModelPath", searchFolder));
        using var client = LoggedInClient(api, AdminId, "Admin");

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        var items = await ReadModelsAsync(response);
        var photo = Model(items, "PhotoCategory");
        photo.Loaded.Should().BeTrue();
        photo.File.Should().Be("photo-category/vision_model_int8.onnx");
        photo.Retrainable.Should().BeFalse();
        ShouldHaveNoMetadata(photo);
        var search = Model(items, "SemanticSearch");
        search.Loaded.Should().BeTrue();
        search.File.Should().Be("semantic-search/model_q4.onnx");
        search.Retrainable.Should().BeFalse();
        ShouldHaveNoMetadata(search);

        api.Services.GetServices<RegisteredOnnxModel>().Should().BeEquivalentTo(new[]
        {
            new RegisteredOnnxModel(MlModelKeys.PhotoCategory),
            new RegisteredOnnxModel(MlModelKeys.SemanticSearch)
        });
        await AssertNoAuditEntryAsync();
    }
}
