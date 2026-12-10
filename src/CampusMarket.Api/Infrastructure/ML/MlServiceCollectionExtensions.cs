using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Moderation;
using CampusMarket.Api.Common.Pricing;
using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Common.Similarity;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Infrastructure.ML.Retraining;
using CampusMarket.Api.Infrastructure.ML.Versions;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.ML;

namespace CampusMarket.Api.Infrastructure.ML;

public static class MlServiceCollectionExtensions
{
    public static IServiceCollection AddCampusMarketMl(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MlOptions>().Bind(configuration.GetSection(MlOptions.SectionName));

        // Decision thresholds chosen on validation data when the models are trained; the API refuses to
        // start with a value outside 0–1.
        services.AddOptions<CategorySuggestionOptions>()
            .Bind(configuration.GetSection(CategorySuggestionOptions.SectionName))
            .Validate(o => IsProbability(o.MinConfidence), "Ml:Category:MinConfidence must be between 0 and 1.")
            .ValidateOnStart();
        services.AddOptions<SpamDetectionOptions>()
            .Bind(configuration.GetSection(SpamDetectionOptions.SectionName))
            .Validate(o => IsProbability(o.Threshold), "Ml:Spam:Threshold must be between 0 and 1.")
            .ValidateOnStart();
        services.AddOptions<MessageSpamOptions>()
            .Bind(configuration.GetSection(MessageSpamOptions.SectionName))
            .Validate(o => IsProbability(o.Threshold) && IsProbability(o.BlockThreshold) && o.BlockThreshold >= o.Threshold,
                "Ml:MessageSpam:Threshold and BlockThreshold must be between 0 and 1, and BlockThreshold not below Threshold.")
            .ValidateOnStart();
        services.AddOptions<DuplicateListingOptions>()
            .Bind(configuration.GetSection(DuplicateListingOptions.SectionName))
            .Validate(o => IsProbability(o.Threshold), "Ml:Duplicates:Threshold must be between 0 and 1.")
            .ValidateOnStart();

        // GetValue with the default of MlOptions: no "?? new MlOptions()" side that runs only when the Ml section is missing.
        var modelsFolder = configuration.GetValue(
            $"{MlOptions.SectionName}:{nameof(MlOptions.ModelsPath)}", new MlOptions().ModelsPath)!;
        var modelsPath = Path.Combine(AppContext.BaseDirectory, modelsFolder);

        // PredictionEnginePool is thread safe and comes from Microsoft.Extensions.ML.
        // The model file path is resolved against AppContext.BaseDirectory, so the API
        // picks up the copy of ml/models/*.zip that the csproj drops next to its binaries.
        // Category and Spam are the exception: they come from the active model version (see AddVersionedModels).
        services.AddPredictionEnginePool<PriceInput, PricePrediction>()
            .FromFile(
                modelName: PriceSuggester.ModelName,
                filePath: Path.Combine(modelsPath, "price-regression.zip"),
                watchForChanges: true);

        services.AddSingleton<IPriceSuggester, PriceSuggester>();

        AddVersionedModels(services);
        // Retraining of the Category and Spam models from the moderators' decisions (Ml:Retraining).
        services.AddCampusMarketRetraining(configuration);

        services.AddPredictionEnginePool<CategoryInput, CategoryPrediction>();
        AddVersionedLoader<CategoryInput, CategoryPrediction>(services, CategorySuggester.ModelName, MlModel.Category);
        services.AddSingleton<ICategorySuggester, CategorySuggester>();

        services.AddPredictionEnginePool<SpamInput, SpamPrediction>();
        AddVersionedLoader<SpamInput, SpamPrediction>(services, SpamDetector.ModelName, MlModel.Spam);
        services.AddSingleton<ISpamDetector, SpamDetector>();

        services.AddPredictionEnginePool<MessageSpamInput, SpamPrediction>()
            .FromFile(
                modelName: MessageSpamDetector.ModelName,
                filePath: Path.Combine(modelsPath, "message-spam.zip"),
                watchForChanges: true);

        services.AddSingleton<IMessageSpamDetector, MessageSpamDetector>();

        services.AddPredictionEnginePool<SimilarInput, SimilarVector>()
            .FromFile(
                modelName: SimilarListingsFinder.ModelName,
                filePath: Path.Combine(modelsPath, "similar-listings.zip"),
                watchForChanges: true);

        services.AddSingleton<ISimilarListingsFinder, SimilarListingsFinder>();

        AddPhotoCategory(services, configuration);

        // The list of every model and its state, for the admin (read-only, no database).
        services.AddSingleton<IMlModelCatalog, MlModelCatalog>();

        return services;
    }

    // The Category and Spam models have versions in the database (retraining, rollback): the active one is
    // held by ActiveModelRegistry and registered/loaded at startup by ModelVersionStartup, before requests.
    private static void AddVersionedModels(IServiceCollection services)
    {
        services.AddSingleton<ActiveModelRegistry>();
        services.AddSingleton<IActiveModels>(sp => sp.GetRequiredService<ActiveModelRegistry>());
        services.AddHostedService<ModelVersionStartup>();
    }

    // Instead of FromFile: the pool of this model name gets its model from the registry and rebuilds its
    // prediction engines when the active version changes.
    private static void AddVersionedLoader<TData, TPrediction>(IServiceCollection services, string modelName, MlModel model)
        where TData : class
        where TPrediction : class, new()
    {
        services.AddOptions<PredictionEnginePoolOptions<TData, TPrediction>>(modelName)
            .Configure<ActiveModelRegistry>((options, registry) => options.ModelLoader = new VersionedModelLoader(registry, model));
    }

    // CLIP is loaded (on the first photo) only when Ml:PhotoCategory:Enabled is true and its files are next to the
    // API (ml/scripts/download-photo-model.sh); otherwise the API still starts and the form simply shows no
    // suggestion from the photo (PhotoCategory.Unavailable).
    private static void AddPhotoCategory(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(PhotoCategoryOptions.SectionName);
        services.AddOptions<PhotoCategoryOptions>()
            .Bind(section)
            .Validate(o => IsProbability(o.MinConfidence), "Ml:PhotoCategory:MinConfidence must be between 0 and 1.")
            .Validate(o => o.Threads is >= 1 and <= 16, "Ml:PhotoCategory:Threads must be between 1 and 16.")
            .ValidateOnStart();

        var options = new PhotoCategoryOptions();
        section.Bind(options);
        var mlOptions = new MlOptions();
        configuration.GetSection(MlOptions.SectionName).Bind(mlOptions);

        if (options.Enabled && ClipPhotoCategorySuggester.FilesExist(options, mlOptions))
            services.TryAddSingleton<IPhotoCategorySuggester, ClipPhotoCategorySuggester>();
        else
            services.TryAddSingleton<IPhotoCategorySuggester, NoPhotoCategorySuggester>();

        // TryAdd keeps a suggester registered earlier (a test fake): CLIP counts as loaded only when it is the one used.
        if (services.Any(d => d.ServiceType == typeof(IPhotoCategorySuggester) && d.ImplementationType == typeof(ClipPhotoCategorySuggester)))
            services.AddSingleton(new RegisteredOnnxModel(MlModelKeys.PhotoCategory));

        // Search by photo reuses the same CLIP vision session: one singleton, two interfaces.
        // Without CLIP the embedder returns PhotoEmbedding.Unavailable and the search is simply off.
        if (services.Any(d => d.ServiceType == typeof(IPhotoCategorySuggester) && d.ImplementationType == typeof(ClipPhotoCategorySuggester)))
            services.TryAddSingleton<IImageEmbedder>(sp => (ClipPhotoCategorySuggester)sp.GetRequiredService<IPhotoCategorySuggester>());
        else
            services.TryAddSingleton<IImageEmbedder, NoImageEmbedder>();

        // Title lane of the search by photo: the text part of CLIP is a separate ONNX session (and tokenizer
        // files); loaded only when PhotoCategory is on and text_model.onnx + vocab.json + merges.txt are next
        // to the vision file. Without them AddCampusMarketSearch leaves IClipTextEmbedder unregistered and
        // the handler returns an empty title list (the visual lane still works).
        if (options.Enabled && ClipTextEmbedder.FilesExist(options))
            services.TryAddSingleton<IClipTextEmbedder, ClipTextEmbedder>();
    }

    // One check for every threshold, so the tests of the settings (one too high, one negative)
    // cover both sides of it.
    private static bool IsProbability(double value) => value is >= 0 and <= 1;
}
