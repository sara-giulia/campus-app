using Amazon.S3;
using CampusMarket.Api.Common.Admin;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Favorites;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Domain.Reviews;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Domain.Views;
using CampusMarket.Api.Features.Admin;
using CampusMarket.Api.Infrastructure.Images;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.Api.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api;

// Database and per-aggregate repositories: the DbContext (PostgreSQL + pgvector),
// every EF repository the handlers resolve through their interface, and photo
// storage (S3 or local disk). Kept as one block so the tests, which share the
// same registrations, see a single place to look for them.
public static partial class CampusMarketSetup
{
    internal static IServiceCollection AddCampusMarketPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        // UseVector: the pgvector type of the search by meaning (ListingEmbeddings.Embedding).
        services.AddDbContext<CampusMarketDbContext>((sp, options) =>
            options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("CampusMarket"), npgsql => npgsql.UseVector()));

        services.AddScoped<IListingRepository, EfListingRepository>();
        services.AddScoped<IMemberRepository, EfMemberRepository>();
        services.AddScoped<IRefreshTokenRepository, EfRefreshTokenRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IFavoriteRepository, EfFavoriteRepository>();
        services.AddScoped<IReportRepository, EfReportRepository>();
        services.AddScoped<IMemberReportRepository, EfMemberReportRepository>();
        services.AddScoped<IReviewRepository, EfReviewRepository>();
        services.AddScoped<ISaleRecordRepository, EfSaleRecordRepository>();
        services.AddScoped<ITrainingExampleRepository, EfTrainingExampleRepository>();
        services.AddScoped<IConversationRepository, EfConversationRepository>();
        services.AddScoped<IOfferRepository, EfOfferRepository>();
        services.AddScoped<IMemberBlockRepository, EfMemberBlockRepository>();
        services.AddScoped<IListingViewRepository, EfListingViewRepository>();
        services.AddScoped<IPasswordResetTokenRepository, EfPasswordResetTokenRepository>();
        services.AddScoped<ITwoFactorChallengeRepository, EfTwoFactorChallengeRepository>();
        services.AddScoped<IPhotoRepository, EfPhotoRepository>();
        services.AddScoped<IListingTranslationRepository, EfListingTranslationRepository>();
        services.AddScoped<IPaymentRepository, EfPaymentRepository>();
        services.AddScoped<IAuditLogRepository, EfAuditLogRepository>();
        services.AddScoped<IModelVersionRepository, EfModelVersionRepository>();
        services.AddScoped<IModelArtifactRepository, EfModelArtifactRepository>();
        services.AddScoped<IRetrainingRunRepository, EfRetrainingRunRepository>();
        services.AddScoped<ISavedSearchRepository, EfSavedSearchRepository>();
        services.AddScoped<INotificationRepository, EfNotificationRepository>();
        services.AddScoped<ICategoryRepository, EfCategoryRepository>();
        services.AddScoped<IPickupPointRepository, EfPickupPointRepository>();

        // Admin dashboard: the database numbers, cached 30 s per period (CachedDashboardStatsReader).
        services.AddScoped<EfDashboardStatsReader>();
        services.AddScoped<IDashboardStatsReader, CachedDashboardStatsReader>();

        services.AddOptions<PhotoStorageOptions>().Bind(configuration.GetSection(PhotoStorageOptions.SectionName));
        AddPhotoStorage(services, configuration);
        services.AddSingleton<IPhotoProcessor, SkiaPhotoProcessor>();
        services.AddSingleton<IShareImageRenderer, SkiaShareImageRenderer>();

        return services;
    }

    // Photo storage: S3-compatible (Supabase on Render) when Storage:S3:ServiceUrl and the two
    // Storage__S3__AccessKey / Storage__S3__SecretKey env vars are set, local disk otherwise. The
    // access key and the secret key are never read from appsettings, so a copy of the configuration
    // file cannot be used to sign requests to the bucket. Keeping both branches here makes the switch
    // configuration-only; the handlers depend on IPhotoStorage and do not change.
    internal static void AddPhotoStorage(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<S3PhotoStorageOptions>().Bind(configuration.GetSection(S3PhotoStorageOptions.SectionName));

        var s3ServiceUrl = configuration[$"{S3PhotoStorageOptions.SectionName}:{nameof(S3PhotoStorageOptions.ServiceUrl)}"];
        var s3AccessKey = Environment.GetEnvironmentVariable("Storage__S3__AccessKey");
        var s3SecretKey = Environment.GetEnvironmentVariable("Storage__S3__SecretKey");

        if (string.IsNullOrWhiteSpace(s3ServiceUrl)
            || string.IsNullOrWhiteSpace(s3AccessKey)
            || string.IsNullOrWhiteSpace(s3SecretKey))
        {
            services.AddSingleton<IPhotoStorage, LocalPhotoStorage>();
            return;
        }

        services.AddSingleton<IAmazonS3>(sp =>
        {
            var s3Options = sp.GetRequiredService<IOptions<S3PhotoStorageOptions>>().Value;
            var config = new AmazonS3Config
            {
                ServiceURL = s3Options.ServiceUrl,
                ForcePathStyle = true,
                AuthenticationRegion = s3Options.Region
            };
            return new AmazonS3Client(s3AccessKey, s3SecretKey, config);
        });
        services.AddSingleton<IPhotoStorage, S3PhotoStorage>();
    }
}
