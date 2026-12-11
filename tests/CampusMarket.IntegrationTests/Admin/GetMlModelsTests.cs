using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Admin.ModelCatalog.GetMlModels;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarket.IntegrationTests.Admin;

// GET /api/v1/admin/ml/models on the normal test host: the real ml-models folder next to the test binaries (the five
// .zip models and their training .json, copied there by the API's csproj), ONNX models switched off.
public sealed class GetMlModelsTests : IntegrationTestBase
{
    private const string Url = "/api/v1/admin/ml/models";

    private static readonly Guid StudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    // The test metrics the catalog shows for each model, in the order it shows them.
    private static readonly string[] CategoryMetrics = ["macroF1", "macroAccuracy", "accuracyAtMinConfidence"];
    private static readonly string[] SpamMetrics = ["f1AtThreshold", "auc", "precision"];
    private static readonly string[] PriceMetrics = ["mae", "mape", "r2"];
    private static readonly string[] SimilarMetrics = ["precisionAt5", "randomPrecisionAt5"];

    // What the real metadata file next to the test binaries says: the models can be retrained, so the expected
    // values are read from the file the API reads, never written in the test.
    private static (string Algorithm, DateTimeOffset TrainedAt, List<MlModelMetricItem> Metrics) RealMetadata(
        string file, string[] metricNames)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ml-models", file)));
        var root = document.RootElement;
        var testMetrics = root.GetProperty("testMetrics");
        return (
            root.GetProperty("algorithm").GetString()!,
            DateTimeOffset.Parse(root.GetProperty("trainedAt").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
            metricNames.Select(name => new MlModelMetricItem(name, testMetrics.GetProperty(name).GetDouble())).ToList());
    }

    private static void ShouldHaveRealMetadata(MlModelItem item, string file, string[] metricNames)
    {
        var expected = RealMetadata(file, metricNames);
        item.Algorithm.Should().Be(expected.Algorithm);
        item.TrainedAt.Should().Be(expected.TrainedAt);
        item.Metrics.Should().Equal(expected.Metrics);
    }

    private async Task AssertNothingChangedAsync()
    {
        (await QueryDbAsync(db => db.Set<ModelVersion>().CountAsync())).Should().Be(2);
        (await QueryDbAsync(db => db.Set<AuditEntry>().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Given_NoToken_When_GettingMlModels_Then_Returns401()
    {
        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Unauthorized");
        problem.Instance.Should().Be(Url);
        await AssertNothingChangedAsync();
    }

    [Fact]
    public async Task Given_Student_When_GettingMlModels_Then_Returns403()
    {
        // Arrange
        AuthenticateAs(StudentId);

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(Json);
        problem!.Code.Should().Be("Auth.Forbidden");
        problem.Instance.Should().Be(Url);
        await AssertNothingChangedAsync();
    }

    [Fact]
    public async Task Given_Admin_When_GettingMlModels_Then_Returns200WithTheSevenModelsInOrder()
    {
        // Arrange
        AuthenticateAs(AdminId, "Admin");

        // Act
        var response = await Client.GetAsync(Url);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<GetMlModelsResponse>(Json);
        var items = body!.Items;
        items.Select(m => m.Key).Should().Equal(
            "Category", "Spam", "MessageSpam", "PriceRegression", "SimilarListings", "PhotoCategory", "SemanticSearch");
        items.Select(m => m.File).Should().Equal(
            "category-classification.zip", "spam-detection.zip", "message-spam.zip", "price-regression.zip",
            "similar-listings.zip", "photo-category/vision_model_int8.onnx", "semantic-search/model_q4.onnx");
        items.Select(m => m.Retrainable).Should().Equal(true, true, false, false, false, false, false);
        // Category and Spam: v0 loaded at startup; the other three .zip files are in ml-models; the test host
        // switches CLIP and Gemma off, so only their do-nothing services are registered.
        items.Select(m => m.Loaded).Should().Equal(true, true, true, true, true, false, false);

        ShouldHaveRealMetadata(items[0], "category-classification.json", CategoryMetrics);
        ShouldHaveRealMetadata(items[1], "spam-detection.json", SpamMetrics);
        ShouldHaveRealMetadata(items[2], "message-spam.json", SpamMetrics);
        ShouldHaveRealMetadata(items[3], "price-regression.json", PriceMetrics);
        ShouldHaveRealMetadata(items[4], "similar-listings.json", SimilarMetrics);
        items.Skip(5).Should().AllSatisfy(onnx =>
        {
            onnx.Algorithm.Should().BeNull();
            onnx.TrainedAt.Should().BeNull();
            onnx.Metrics.Should().BeEmpty();
        });

        Factory.Services.GetServices<RegisteredOnnxModel>().Should().BeEmpty();
        await AssertNothingChangedAsync();
    }
}
