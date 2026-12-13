using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.UnitTests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.Search;

// The only unit tests that write to disk: empty model files in a new folder under the temp path,
// deleted in Dispose. The embedder is never resolved, so the empty files are never loaded.
public sealed class SearchServiceCollectionExtensionsTests : IDisposable
{
    private readonly string _modelFolder = Path.Combine(Path.GetTempPath(), $"campusmarket-search-{Guid.NewGuid():N}");

    public SearchServiceCollectionExtensionsTests() => Directory.CreateDirectory(_modelFolder);

    public void Dispose() => Directory.Delete(_modelFolder, recursive: true);

    private void CreateEmptyFiles(params string[] names)
    {
        foreach (var name in names)
            File.WriteAllBytes(Path.Combine(_modelFolder, name), []);
    }

    private ServiceCollection AddSearch(bool enabled, ServiceCollection? services = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SemanticSearch:Enabled"] = enabled ? "true" : "false",
                ["SemanticSearch:ModelPath"] = _modelFolder
            })
            .Build();
        services ??= new ServiceCollection();
        services.AddCampusMarketSearch(configuration);
        return services;
    }

    [Fact]
    public void Given_EnabledAndAllModelFiles_When_Adding_Then_RegistersGemmaTextEmbedderAsSingleton()
    {
        CreateEmptyFiles(GemmaTextEmbedder.ModelFile, GemmaTextEmbedder.WeightsFile, GemmaTextEmbedder.TokenizerFile);

        var services = AddSearch(enabled: true);

        var embedder = services.Should().ContainSingle(d => d.ServiceType == typeof(ITextEmbedder)).Subject;
        embedder.Lifetime.Should().Be(ServiceLifetime.Singleton);
        embedder.ImplementationType.Should().Be<GemmaTextEmbedder>();
    }

    [Fact]
    public void Given_EnabledAndOneModelFileMissing_When_Adding_Then_RegistersNoEmbedder()
    {
        CreateEmptyFiles(GemmaTextEmbedder.ModelFile, GemmaTextEmbedder.WeightsFile);

        var services = AddSearch(enabled: true);

        services.Should().NotContain(d => d.ServiceType == typeof(ITextEmbedder));
    }

    [Fact]
    public void Given_DisabledAndAllModelFiles_When_Adding_Then_RegistersNoEmbedder()
    {
        CreateEmptyFiles(GemmaTextEmbedder.ModelFile, GemmaTextEmbedder.WeightsFile, GemmaTextEmbedder.TokenizerFile);

        var services = AddSearch(enabled: false);

        services.Should().NotContain(d => d.ServiceType == typeof(ITextEmbedder));
    }

    [Fact]
    public async Task Given_NoEmbedder_When_ResolvingSemanticSearch_Then_ReturnsNoSemanticSearchThatFindsNothing()
    {
        var services = AddSearch(enabled: false);
        services.AddLogging();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var search = scope.ServiceProvider.GetRequiredService<ISemanticSearch>();

        search.Should().BeOfType<NoSemanticSearch>();
        (await search.FindAsync("laptop", CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NoClipTextEmbedder_When_ResolvingClipTitleSearch_Then_ReturnsNoClipTitleSearch()
    {
        var services = AddSearch(enabled: false);
        services.AddLogging();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var search = scope.ServiceProvider.GetRequiredService<IClipTitleSearch>();

        search.Should().BeOfType<NoClipTitleSearch>();
        services.Should().ContainSingle(d => d.ServiceType == typeof(IClipTitleSearch))
            .Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    // Covers the "else" branch of the IClipTitleSearch factory: with IClipTextEmbedder registered the factory
    // asks ActivatorUtilities for the real PgClipTitleSearch, which depends on CampusMarketDbContext — not
    // registered here, so resolving throws. The throw proves the factory took the non-null branch (the null
    // branch would return NoClipTitleSearch without touching the DB).
    [Fact]
    public async Task Given_ClipTextEmbedderRegistered_When_ResolvingClipTitleSearch_Then_TakesTheRealFactoryBranch()
    {
        var services = AddSearch(enabled: false);
        services.AddLogging();
        services.AddSingleton<IClipTextEmbedder>(new FakeClipTextEmbedder());
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        Action resolve = () => scope.ServiceProvider.GetRequiredService<IClipTitleSearch>();

        resolve.Should().Throw<InvalidOperationException>()
            .WithMessage("*CampusMarketDbContext*");
    }


    [Fact]
    public async Task Given_NoEmbedder_When_ResolvingDuplicateListingFinder_Then_ReturnsNoDuplicateListingFinder()
    {
        var services = AddSearch(enabled: false);
        services.AddLogging();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var finder = scope.ServiceProvider.GetRequiredService<IDuplicateListingFinder>();

        finder.Should().BeOfType<NoDuplicateListingFinder>();
        services.Should().ContainSingle(d => d.ServiceType == typeof(IDuplicateListingFinder))
            .Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public void Given_DefaultNumbers_When_ResolvingOptions_Then_PassesValidation()
    {
        using var provider = AddSearch(enabled: false).BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<SemanticSearchOptions>>().Value;

        options.Rules.Should().Be(SemanticSelectionRules.Default);
        options.ModelPath.Should().Be(_modelFolder);
    }

    [Theory]
    [InlineData("MinSimilarity", "0", "SemanticSearch:MinSimilarity must be between 0 and 1.")]
    [InlineData("MinSimilarity", "1", "SemanticSearch:MinSimilarity must be between 0 and 1.")]
    [InlineData("MaxDistanceFromBest", "-0.01", "SemanticSearch:MaxDistanceFromBest must be between 0 and 2.")]
    [InlineData("MaxDistanceFromBest", "2.01", "SemanticSearch:MaxDistanceFromBest must be between 0 and 2.")]
    [InlineData("MaxResults", "0", "SemanticSearch:MaxResults must be between 1 and 100.")]
    [InlineData("MaxResults", "101", "SemanticSearch:MaxResults must be between 1 and 100.")]
    [InlineData("Threads", "0", "SemanticSearch:Threads must be between 1 and 16.")]
    [InlineData("Threads", "17", "SemanticSearch:Threads must be between 1 and 16.")]
    public void Given_NumberOutsideItsRange_When_ResolvingOptions_Then_ThrowsWithTheMessage(string key, string value, string message)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SemanticSearch:Enabled"] = "false",
                [$"SemanticSearch:{key}"] = value
            })
            .Build();
        using var provider = new ServiceCollection().AddCampusMarketSearch(configuration).BuildServiceProvider();

        Action act = () => _ = provider.GetRequiredService<IOptions<SemanticSearchOptions>>().Value;

        act.Should().Throw<OptionsValidationException>().Which.Failures.Should().Equal(message);
    }

    private static ServiceProvider BuildWithIndexing(Dictionary<string, string?> indexing)
    {
        var settings = indexing.ToDictionary(kv => $"{IndexingOptions.SectionName}:{kv.Key}", kv => kv.Value);
        settings["SemanticSearch:Enabled"] = "false";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddCampusMarketSearch(configuration).BuildServiceProvider();
    }

    [Fact]
    public void Given_NoIndexingSettings_When_ResolvingIndexingOptions_Then_UsesOneMinuteAnd200Titles()
    {
        using var provider = BuildWithIndexing(new());

        var options = provider.GetRequiredService<IOptions<IndexingOptions>>().Value;

        IndexingOptions.SectionName.Should().Be("Search:Indexing");
        options.Period.Should().Be(TimeSpan.FromMinutes(1));
        options.TitleBatchSize.Should().Be(200);
    }

    [Fact]
    public void Given_IndexingSettings_When_ResolvingIndexingOptions_Then_BindsThemFromTheSection()
    {
        using var provider = BuildWithIndexing(new() { ["Period"] = "00:00:30", ["TitleBatchSize"] = "50" });

        var options = provider.GetRequiredService<IOptions<IndexingOptions>>().Value;

        options.Period.Should().Be(TimeSpan.FromSeconds(30));
        options.TitleBatchSize.Should().Be(50);
    }

    [Theory]
    [InlineData("00:00:00.0010000", "1")]
    [InlineData("1.00:00:00", "10000")]
    public async Task Given_IndexingValuesAtTheirLimits_When_ValidatingAtStartup_Then_Passes(string period, string batchSize)
    {
        await using var provider = BuildWithIndexing(new() { ["Period"] = period, ["TitleBatchSize"] = batchSize });

        var act = () => provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    [Theory]
    [InlineData("Period", "00:00:00", "Search:Indexing:Period must be more than 0 and at most 1 day.")]
    [InlineData("Period", "-00:00:01", "Search:Indexing:Period must be more than 0 and at most 1 day.")]
    [InlineData("Period", "1.00:00:00.0010000", "Search:Indexing:Period must be more than 0 and at most 1 day.")]
    [InlineData("TitleBatchSize", "0", "Search:Indexing:TitleBatchSize must be between 1 and 10000.")]
    [InlineData("TitleBatchSize", "10001", "Search:Indexing:TitleBatchSize must be between 1 and 10000.")]
    public async Task Given_IndexingValueOutsideItsRange_When_ValidatingAtStartup_Then_ThrowsWithTheMessage(
        string key, string value, string message)
    {
        await using var provider = BuildWithIndexing(new() { [key] = value });

        var act = () => provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<OptionsValidationException>()).Which.Failures.Should().Equal(message);
    }

    [Fact]
    public void Given_Configuration_When_Adding_Then_RegistersTheSignalAndTheCacheAsSingletons()
    {
        var services = AddSearch(enabled: false);

        services.Should().ContainSingle(d => d.ServiceType == typeof(ListingIndexSignal))
            .Which.Lifetime.Should().Be(ServiceLifetime.Singleton);
        services.Should().ContainSingle(d => d.ServiceType == typeof(QueryEmbeddingCache))
            .Which.Lifetime.Should().Be(ServiceLifetime.Singleton);
    }

    [Fact]
    public void Given_Configuration_When_Adding_Then_RegistersEveryIndexingHostedService()
    {
        var services = AddSearch(enabled: false);

        var hosted = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
        hosted.Should().HaveCount(3);
        hosted.Select(d => d.ImplementationType).Should().BeEquivalentTo(
            new[] { typeof(ListingIndexService), typeof(ListingPhotoIndexService), typeof(ListingTitleIndexService) });
    }

    [Fact]
    public void Given_GemmaTextEmbedderRegistered_When_Adding_Then_RegistersTheSemanticSearchMarker()
    {
        CreateEmptyFiles(GemmaTextEmbedder.ModelFile, GemmaTextEmbedder.WeightsFile, GemmaTextEmbedder.TokenizerFile);

        var services = AddSearch(enabled: true);

        var marker = services.Should().ContainSingle(d => d.ServiceType == typeof(RegisteredOnnxModel)).Subject;
        marker.Lifetime.Should().Be(ServiceLifetime.Singleton);
        marker.ImplementationInstance.Should().Be(new RegisteredOnnxModel(MlModelKeys.SemanticSearch));
    }

    [Fact]
    public void Given_NoEmbedder_When_Adding_Then_RegistersNoMarker()
    {
        CreateEmptyFiles(GemmaTextEmbedder.ModelFile, GemmaTextEmbedder.WeightsFile, GemmaTextEmbedder.TokenizerFile);

        var services = AddSearch(enabled: false);

        services.Should().NotContain(d => d.ServiceType == typeof(RegisteredOnnxModel));
    }

    [Fact]
    public void Given_EmbedderRegisteredBeforeAndAllModelFiles_When_Adding_Then_KeepsItAndRegistersNoMarker()
    {
        CreateEmptyFiles(GemmaTextEmbedder.ModelFile, GemmaTextEmbedder.WeightsFile, GemmaTextEmbedder.TokenizerFile);
        var services = new ServiceCollection();
        services.AddSingleton<ITextEmbedder, KeptEmbedder>();

        AddSearch(enabled: true, services);

        services.Should().ContainSingle(d => d.ServiceType == typeof(ITextEmbedder))
            .Which.ImplementationType.Should().Be<KeptEmbedder>();
        services.Should().NotContain(d => d.ServiceType == typeof(RegisteredOnnxModel));
    }

    private sealed class KeptEmbedder : ITextEmbedder
    {
        public string ModelName => "kept";

        public float[] EmbedQuery(string query) => [];

        public float[] EmbedListing(string title, string? description) => [];
    }
}
