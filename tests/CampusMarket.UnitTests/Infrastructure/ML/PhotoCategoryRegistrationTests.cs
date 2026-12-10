using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Infrastructure.ML;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CampusMarket.UnitTests.Infrastructure.ML;

// AddCampusMarketMl on a plain ServiceCollection. The CLIP suggester is never resolved, so no model is loaded;
// the only files are empty ones in a new folder under the temp path, deleted in Dispose.
public sealed class PhotoCategoryRegistrationTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"campusmarket-photo-{Guid.NewGuid():N}");

    public PhotoCategoryRegistrationTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static ServiceCollection AddMl(Dictionary<string, string?> settings, ServiceCollection? services = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        services ??= new ServiceCollection();
        services.AddCampusMarketMl(configuration);
        return services;
    }

    private Dictionary<string, string?> ModelSettings(string enabled) => new()
    {
        ["Ml:ModelsPath"] = _folder,
        ["Ml:PhotoCategory:Enabled"] = enabled,
        ["Ml:PhotoCategory:ModelPath"] = _folder
    };

    private void CreateModelFiles()
    {
        File.WriteAllBytes(Path.Combine(_folder, ClipPhotoCategorySuggester.ModelFile), []);
        File.WriteAllBytes(Path.Combine(_folder, PhotoCategoryPrompts.FileName), []);
    }

    private static ServiceDescriptor SuggesterDescriptor(ServiceCollection services) =>
        services.Single(d => d.ServiceType == typeof(IPhotoCategorySuggester));

    private static PhotoCategoryOptions ResolveOptions(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var provider = new ServiceCollection().AddCampusMarketMl(configuration).BuildServiceProvider();
        return provider.GetRequiredService<IOptions<PhotoCategoryOptions>>().Value;
    }

    [Fact]
    public void Given_PhotoCategoryDisabled_When_Registering_Then_SuggesterIsNoPhotoCategorySuggester()
    {
        CreateModelFiles();
        var services = AddMl(ModelSettings("false"));

        using var provider = services.BuildServiceProvider();

        SuggesterDescriptor(services).Lifetime.Should().Be(ServiceLifetime.Singleton);
        provider.GetRequiredService<IPhotoCategorySuggester>().Should().BeOfType<NoPhotoCategorySuggester>();
    }

    [Fact]
    public void Given_EnabledButEmptyModelFolder_When_Registering_Then_SuggesterIsNoPhotoCategorySuggester()
    {
        var services = AddMl(ModelSettings("true"));

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IPhotoCategorySuggester>().Should().BeOfType<NoPhotoCategorySuggester>();
    }

    [Fact]
    public void Given_EnabledAndOnlyTheModelFile_When_Registering_Then_SuggesterIsNoPhotoCategorySuggester()
    {
        File.WriteAllBytes(Path.Combine(_folder, ClipPhotoCategorySuggester.ModelFile), []);
        var services = AddMl(ModelSettings("true"));

        var descriptor = SuggesterDescriptor(services);

        descriptor.ImplementationType.Should().Be<NoPhotoCategorySuggester>();
    }

    [Fact]
    public void Given_EnabledAndBothFiles_When_Registering_Then_SuggesterIsClipSingleton()
    {
        CreateModelFiles();
        var services = AddMl(ModelSettings("true"));

        var descriptor = SuggesterDescriptor(services);

        descriptor.ImplementationType.Should().Be<ClipPhotoCategorySuggester>();
        descriptor.Lifetime.Should().Be(ServiceLifetime.Singleton);
    }

    [Fact]
    public void Given_SuggesterRegisteredBefore_When_Registering_Then_ItIsKept()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IPhotoCategorySuggester, KeptSuggester>();

        AddMl(ModelSettings("false"), services);

        SuggesterDescriptor(services).ImplementationType.Should().Be<KeptSuggester>();
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("1.01")]
    public void Given_MinConfidenceOutsideZeroToOne_When_ResolvingOptions_Then_Throws(string minConfidence)
    {
        var settings = new Dictionary<string, string?> { ["Ml:PhotoCategory:MinConfidence"] = minConfidence };

        Action act = () => ResolveOptions(settings);

        act.Should().Throw<OptionsValidationException>()
            .Which.Failures.Should().Contain("Ml:PhotoCategory:MinConfidence must be between 0 and 1.");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("17")]
    public void Given_ThreadsOutsideOneToSixteen_When_ResolvingOptions_Then_Throws(string threads)
    {
        var settings = new Dictionary<string, string?> { ["Ml:PhotoCategory:Threads"] = threads };

        Action act = () => ResolveOptions(settings);

        act.Should().Throw<OptionsValidationException>()
            .Which.Failures.Should().Contain("Ml:PhotoCategory:Threads must be between 1 and 16.");
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("1", 1)]
    public void Given_MinConfidenceAtTheEdges_When_ResolvingOptions_Then_IsAccepted(string minConfidence, double expected)
    {
        var settings = new Dictionary<string, string?> { ["Ml:PhotoCategory:MinConfidence"] = minConfidence };

        var options = ResolveOptions(settings);

        options.MinConfidence.Should().Be(expected);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("16", 16)]
    public void Given_ThreadsAtTheEdges_When_ResolvingOptions_Then_IsAccepted(string threads, int expected)
    {
        var settings = new Dictionary<string, string?> { ["Ml:PhotoCategory:Threads"] = threads };

        var options = ResolveOptions(settings);

        options.Threads.Should().Be(expected);
    }

    [Fact]
    public void Given_ClipSuggesterRegistered_When_Registering_Then_RegistersThePhotoCategoryMarker()
    {
        CreateModelFiles();

        var services = AddMl(ModelSettings("true"));

        var marker = services.Should().ContainSingle(d => d.ServiceType == typeof(RegisteredOnnxModel)).Subject;
        marker.Lifetime.Should().Be(ServiceLifetime.Singleton);
        marker.ImplementationInstance.Should().Be(new RegisteredOnnxModel(MlModelKeys.PhotoCategory));
    }

    [Fact]
    public void Given_PhotoCategoryDisabled_When_Registering_Then_RegistersNoMarker()
    {
        CreateModelFiles();

        var services = AddMl(ModelSettings("false"));

        services.Should().NotContain(d => d.ServiceType == typeof(RegisteredOnnxModel));
    }

    [Fact]
    public void Given_SuggesterRegisteredBeforeAndBothFiles_When_Registering_Then_RegistersNoMarker()
    {
        CreateModelFiles();
        var services = new ServiceCollection();
        services.AddSingleton<IPhotoCategorySuggester, KeptSuggester>();

        AddMl(ModelSettings("true"), services);

        SuggesterDescriptor(services).ImplementationType.Should().Be<KeptSuggester>();
        services.Should().NotContain(d => d.ServiceType == typeof(RegisteredOnnxModel));
    }

    [Fact]
    public void Given_Configuration_When_Registering_Then_RegistersTheModelCatalogAsSingleton()
    {
        var services = AddMl(ModelSettings("false"));

        var catalog = services.Should().ContainSingle(d => d.ServiceType == typeof(IMlModelCatalog)).Subject;
        catalog.ImplementationType.Should().Be<MlModelCatalog>();
        catalog.Lifetime.Should().Be(ServiceLifetime.Singleton);
    }

    [Fact]
    public void Given_EnabledButTextFilesMissing_When_Registering_Then_ClipTextEmbedderNotRegistered()
    {
        CreateModelFiles();
        var services = AddMl(ModelSettings("true"));

        services.Should().NotContain(d => d.ServiceType == typeof(IClipTextEmbedder));
    }

    [Fact]
    public void Given_EnabledAndAllTextFiles_When_Registering_Then_ClipTextEmbedderIsSingleton()
    {
        CreateModelFiles();
        File.WriteAllBytes(Path.Combine(_folder, ClipTextEmbedder.ModelFile), []);
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.VocabFile), "{}");
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.MergesFile), "#version: 0.2");

        var services = AddMl(ModelSettings("true"));

        var descriptor = services.Should().ContainSingle(d => d.ServiceType == typeof(IClipTextEmbedder)).Subject;
        descriptor.ImplementationType.Should().Be<ClipTextEmbedder>();
        descriptor.Lifetime.Should().Be(ServiceLifetime.Singleton);
    }

    [Fact]
    public void Given_DisabledButAllTextFiles_When_Registering_Then_ClipTextEmbedderNotRegistered()
    {
        CreateModelFiles();
        File.WriteAllBytes(Path.Combine(_folder, ClipTextEmbedder.ModelFile), []);
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.VocabFile), "{}");
        File.WriteAllText(Path.Combine(_folder, ClipTokenizer.MergesFile), "#version: 0.2");

        var services = AddMl(ModelSettings("false"));

        services.Should().NotContain(d => d.ServiceType == typeof(IClipTextEmbedder));
    }

    private sealed class KeptSuggester : IPhotoCategorySuggester
    {
        public Result<CategorySuggestion> Suggest(byte[] image) =>
            Result<CategorySuggestion>.Failure(NoPhotoCategorySuggester.Unavailable);
    }
}
