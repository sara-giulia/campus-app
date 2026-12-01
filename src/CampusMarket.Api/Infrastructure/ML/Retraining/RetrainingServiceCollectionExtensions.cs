using CampusMarket.Api.Common.Categories;
using CampusMarket.Api.Common.Events;
using CampusMarket.Api.Common.ML;
using CampusMarket.Api.Common.Moderation;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Infrastructure.Events;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.Api.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.ML.Retraining;

public static class RetrainingServiceCollectionExtensions
{
    /// <summary>
    /// The API side (called from AddCampusMarketMl): the options, the runner, and the executor chosen by
    /// Ml:Retraining (Disabled, InProcess with its background service, or GitHubActions), plus the watchdog.
    /// </summary>
    public static IServiceCollection AddCampusMarketRetraining(this IServiceCollection services, IConfiguration configuration)
    {
        AddRetrainingOptions(services, configuration);
        services.AddSingleton<RetrainingRunner>();

        var options = new RetrainingOptions();
        configuration.GetSection(RetrainingOptions.SectionName).Bind(options);

        if (!options.Enabled)
        {
            services.AddSingleton<IRetrainingExecutor, DisabledRetrainingExecutor>();
            return services;
        }

        switch (options.Executor)
        {
            case RetrainingExecutorKind.GitHubActions:
                services.AddHttpClient<IRetrainingExecutor, GitHubActionsRetrainingExecutor>((sp, client) =>
                    GitHubActionsRetrainingExecutor.Configure(client, sp.GetRequiredService<IOptions<RetrainingOptions>>().Value.GitHub));
                break;
            default:
                services.AddSingleton<RetrainingQueue>();
                services.AddSingleton<IRetrainingExecutor, InProcessRetrainingExecutor>();
                services.AddHostedService<InProcessRetrainingService>();
                break;
        }

        services.AddHostedService<RetrainingRunWatchdog>();
        return services;
    }

    /// <summary>
    /// The worker side, for ml/CampusMarket.ML.Retrainer (the retrain.yml workflow): the same RetrainingRunner,
    /// DbContext, repositories and unit of work as the API, without the rest of the API. The connection string is
    /// ConnectionStrings:CampusMarket.
    /// </summary>
    public static IServiceCollection AddRetrainingWorker(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddOptions<MlOptions>().Bind(configuration.GetSection(MlOptions.SectionName));
        services.AddOptions<CategorySuggestionOptions>().Bind(configuration.GetSection(CategorySuggestionOptions.SectionName));
        services.AddOptions<SpamDetectionOptions>().Bind(configuration.GetSection(SpamDetectionOptions.SectionName));
        AddRetrainingOptions(services, configuration);

        services.AddDbContext<CampusMarketDbContext>((sp, options) =>
            options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("CampusMarket"), npgsql => npgsql.UseVector()));
        services.AddScoped<IRetrainingRunRepository, EfRetrainingRunRepository>();
        services.AddScoped<ITrainingExampleRepository, EfTrainingExampleRepository>();
        services.AddScoped<IModelVersionRepository, EfModelVersionRepository>();
        services.AddScoped<IModelArtifactRepository, EfModelArtifactRepository>();
        services.AddScoped<IAuditLogRepository, EfAuditLogRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        // EfUnitOfWork tells the live connections and the search indexer after a save; the worker has neither,
        // and it saves no notification, message or listing, so these stay idle.
        services.AddOptions<LiveEventsOptions>().Bind(configuration.GetSection(LiveEventsOptions.SectionName));
        services.AddSingleton<ILiveEvents, InMemoryLiveEvents>();
        services.AddSingleton<ListingIndexSignal>();

        services.AddSingleton<RetrainingRunner>();
        return services;
    }

    private static void AddRetrainingOptions(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RetrainingOptions>()
            .Bind(configuration.GetSection(RetrainingOptions.SectionName))
            .Validate(o => o.FeedbackWeight is >= 1 and <= 100, "Ml:Retraining:FeedbackWeight must be between 1 and 100.")
            .Validate(o => o.FeedbackHoldoutPercent is >= 0 and <= 90, "Ml:Retraining:FeedbackHoldoutPercent must be between 0 and 90.")
            .Validate(o => o.MinNewExamples >= 0 && o.MinSpamPerLabel >= 0 && o.MinCategoryExamples >= 0,
                "Ml:Retraining minimums must not be negative.")
            .Validate(o => o.QueuedTimeoutMinutes >= 1 && o.RunningTimeoutMinutes >= 1,
                "Ml:Retraining:QueuedTimeoutMinutes and RunningTimeoutMinutes must be at least 1.")
            .Validate(o => Uri.TryCreate(o.GitHub.ApiBaseUrl, UriKind.Absolute, out _),
                "Ml:Retraining:GitHub:ApiBaseUrl must be an absolute URL.")
            .ValidateOnStart();
    }
}
