using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Infrastructure.Background;
using CampusMarket.Api.Infrastructure.ML;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CampusMarket.Api.Infrastructure.Search;

public static class SearchServiceCollectionExtensions
{
    // The search by meaning is on when an ITextEmbedder is registered: the real model when
    // SemanticSearch:Enabled is true and its files are next to the API, or a fake one in the
    // integration tests. Without one the search uses the words only (NoSemanticSearch).
    public static IServiceCollection AddCampusMarketSearch(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(SemanticSearchOptions.SectionName);
        services.AddOptions<SemanticSearchOptions>()
            .Bind(section)
            .Validate(o => o.MinSimilarity is > 0 and < 1, "SemanticSearch:MinSimilarity must be between 0 and 1.")
            .Validate(o => o.MaxDistanceFromBest is >= 0 and <= 2, "SemanticSearch:MaxDistanceFromBest must be between 0 and 2.")
            .Validate(o => o.MaxResults is >= 1 and <= 100, "SemanticSearch:MaxResults must be between 1 and 100.")
            .Validate(o => o.Threads is >= 1 and <= 16, "SemanticSearch:Threads must be between 1 and 16.")
            .ValidateOnStart();

        var options = new SemanticSearchOptions();
        section.Bind(options);
        if (options.Enabled && GemmaTextEmbedder.FilesExist(options.FullModelPath))
            services.TryAddSingleton<ITextEmbedder, GemmaTextEmbedder>();
        // For the admin's list of models (MlModelCatalog): Gemma counts as loaded only when it is the embedder used,
        // not a fake one registered earlier (TryAdd keeps that one).
        if (services.Any(d => d.ServiceType == typeof(ITextEmbedder) && d.ImplementationType == typeof(GemmaTextEmbedder)))
            services.AddSingleton(new RegisteredOnnxModel(MlModelKeys.SemanticSearch));

        // Pass period and title batch of the search-by-photo indexing; the defaults are the production values.
        services.AddOptions<IndexingOptions>()
            .Bind(configuration.GetSection(IndexingOptions.SectionName))
            .Validate(o => o.Period > TimeSpan.Zero && o.Period <= TimeSpan.FromDays(1), "Search:Indexing:Period must be more than 0 and at most 1 day.")
            .Validate(o => o.TitleBatchSize is >= 1 and <= 10_000, "Search:Indexing:TitleBatchSize must be between 1 and 10000.")
            .ValidateOnStart();

        services.AddSingleton<ListingIndexSignal>();
        services.AddSingleton<QueryEmbeddingCache>();
        // Through a factory, like ISemanticSearch: without an embedder nobody asks for it, and the
        // Development check of every registration at start would fail on a type it cannot build.
        services.AddScoped(sp => ActivatorUtilities.CreateInstance<ListingIndexer>(sp));
        services.AddScoped<ISemanticSearch>(sp => sp.GetService<ITextEmbedder>() is null
            ? new NoSemanticSearch()
            : ActivatorUtilities.CreateInstance<SemanticListingSearch>(sp));
        services.AddScoped<IDuplicateListingFinder>(sp => sp.GetService<ITextEmbedder>() is null
            ? new NoDuplicateListingFinder()
            : ActivatorUtilities.CreateInstance<DuplicateListingFinder>(sp));
        services.AddHostedService<ListingIndexService>();

        // Search by photo: the indexer and its background pass are only useful when CLIP is loaded; without
        // it the service logs once and returns, and the search endpoint answers 503 without touching the DB.
        services.AddScoped<IListingPhotoEmbeddingStore, EfListingPhotoEmbeddingStore>();
        services.AddScoped<IPhotoSemanticSearch, PgPhotoSemanticSearch>();
        services.AddScoped(sp => ActivatorUtilities.CreateInstance<ListingPhotoIndexer>(sp));
        services.AddHostedService<ListingPhotoIndexService>();

        // Title lane of the search by photo: only when the CLIP text embedder is registered (ml-models has
        // text_model.onnx + vocab.json + merges.txt). Without it the search returns an empty title list.
        services.AddScoped<IClipTitleSearch>(sp => sp.GetService<IClipTextEmbedder>() is null
            ? new NoClipTitleSearch()
            : ActivatorUtilities.CreateInstance<PgClipTitleSearch>(sp));
        services.AddScoped(sp => ActivatorUtilities.CreateInstance<ListingTitleIndexer>(sp));
        services.AddHostedService<ListingTitleIndexService>();

        return services;
    }
}
