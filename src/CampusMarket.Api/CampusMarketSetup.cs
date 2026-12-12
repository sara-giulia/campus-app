using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Admin;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Observability;
using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Listings;
using CampusMarket.Api.Features.Listings.ExpireListings;
using CampusMarket.Api.Features.Listings.ExpireReservations;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Features.Members;
using CampusMarket.Api.Features.Photos.GenerateListingImage;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.Api.Infrastructure.Observability;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.Api.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using CampusMarket.Api.Infrastructure.Auth;
using CampusMarket.Api.Features.Auth;
using System.Text;
using CampusMarket.Api.Common.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using CampusMarket.Api.Domain.Conversations;
using CampusMarket.Api.Domain.Favorites;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Infrastructure.Storage;
using CampusMarket.Api.Features.Photos;
using CampusMarket.Api.Features.Conversations;
using CampusMarket.Api.Features.Favorites;
using CampusMarket.Api.Domain.Reports;
using CampusMarket.Api.Domain.TrainingExamples;
using CampusMarket.Api.Domain.ModelVersions;
using CampusMarket.Api.Features.Moderation;
using CampusMarket.Api.Domain.Reviews;
using CampusMarket.Api.Features.Reviews;
using CampusMarket.Api.Features.Admin;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Infrastructure.Mailing;
using CampusMarket.Api.Domain.Notifications;
using CampusMarket.Api.Features.Notifications;
using CampusMarket.Api.Domain.Categories;
using CampusMarket.Api.Features.Categories;
using CampusMarket.Api.Domain.PickupPoints;
using CampusMarket.Api.Features.PickupPoints;
using CampusMarket.Api.Common.Events;
using CampusMarket.Api.Infrastructure.Events;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Translations;
using CampusMarket.Api.Infrastructure.Translation;
using CampusMarket.Api.Infrastructure.Images;
using CampusMarket.Api.Common.Listings;
using CampusMarket.Api.Domain.Offers;
using CampusMarket.Api.Domain.Payments;
using CampusMarket.Api.Domain.Blocks;
using CampusMarket.Api.Features.Blocks;
using CampusMarket.Api.Domain.Views;
using CampusMarket.Api.Features.Views;
using CampusMarket.Api.Features.Offers;
using CampusMarket.Api.Infrastructure.Search;
using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Infrastructure.Payments;
using CampusMarket.Api.Features.Payments;
using Amazon.S3;
using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Push;
using CampusMarket.Api.Features.Push;
using CampusMarket.Api.Infrastructure.Push;
using CampusMarket.Api.Domain.SavedSearches;
using CampusMarket.Api.Features.SavedSearches;
using CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;
using CampusMarket.Api.Features.WeeklyDigest;
using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

namespace CampusMarket.Api;

/// The whole app setup in one place. Program.cs uses it to run the API,
/// and the API tests use it to start the same API on a free port.
public static class CampusMarketSetup
{
    public const string FrontendCorsPolicy = "Frontend";

    public static IServiceCollection AddCampusMarket(this IServiceCollection services, IConfiguration configuration)
    {
        // Application clock: tests can replace it with a fake clock
        services.AddSingleton(TimeProvider.System);

        // Observability: a named Meter (OpenTelemetry can read it later) and
        // an in-memory aggregator served at /api/v1/admin/metrics. Singletons
        // so counters survive across requests.
        services.AddSingleton<CampusMarketMeters>();
        services.AddSingleton<MetricsRegistry>();
        services.AddSingleton<IRequestMetricsSummary, RequestMetricsSummary>();

        services.AddCampusMarketMl(configuration);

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
        // Admin dashboard: the database numbers, cached 30 s per period (CachedDashboardStatsReader).
        services.AddScoped<EfDashboardStatsReader>();
        services.AddScoped<IDashboardStatsReader, CachedDashboardStatsReader>();
        services.AddOptions<PhotoStorageOptions>().Bind(configuration.GetSection(PhotoStorageOptions.SectionName));
        AddPhotoStorage(services, configuration);
        services.AddSingleton<IPhotoProcessor, SkiaPhotoProcessor>();
        services.AddSingleton<IShareImageRenderer, SkiaShareImageRenderer>();
        services.AddScoped<INotificationRepository, EfNotificationRepository>();
        services.AddOptions<LiveEventsOptions>()
            .Bind(configuration.GetSection(LiveEventsOptions.SectionName))
            .Validate(o => o.HeartbeatSeconds is >= 1 and <= 300, "LiveEvents:HeartbeatSeconds must be between 1 and 300.")
            .ValidateOnStart();
        // One instance for the whole app: every request and the unit of work see the same open connections.
        services.AddSingleton<ILiveEvents, InMemoryLiveEvents>();
        services.AddScoped<ICategoryRepository, EfCategoryRepository>();
        services.AddScoped<IPickupPointRepository, EfPickupPointRepository>();
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddOptions<JwtOptions>().BindConfiguration("Jwt");
        services.AddOptions<LockoutOptions>()
            .Bind(configuration.GetSection(LockoutOptions.SectionName))
            .Validate(o => o.MaxFailedAttempts >= 1, "Auth:Lockout:MaxFailedAttempts must be at least 1.")
            .Validate(o => o.FailureWindow > TimeSpan.Zero, "Auth:Lockout:FailureWindow must be positive.")
            .Validate(o => o.LockoutDuration > TimeSpan.Zero, "Auth:Lockout:LockoutDuration must be positive.")
            .ValidateOnStart();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Google "Continue with Google" sign-in. ClientId, ClientSecret and the allowed RedirectUris
        // are read from the Google section (with the standard Google__ClientId / Google__ClientSecret
        // environment variables taking precedence over appsettings.*.json), so no secret ever lives
        // in a committed file. Only ClientId is used by the ID-token verifier here (to check the
        // token's audience); the other two document the OAuth configuration for later flows.
        services.AddOptions<GoogleOptions>().Bind(configuration.GetSection(GoogleOptions.SectionName));
        services.AddHttpClient<IGoogleIdTokenVerifier, GoogleIdTokenVerifier>(client =>
            client.BaseAddress = new Uri("https://oauth2.googleapis.com/"));

        // Suspension check on every authenticated request (SuspensionJwtEvents), cached for 30 seconds.
        services.AddMemoryCache();
        services.AddScoped<ISuspensionCheck, CachedSuspensionCheck>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    NameClaimType = "sub",
                    RoleClaimType = "role"
                };
                // A token issued before a suspension stops working at once (not after 15 minutes).
                options.Events = SuspensionJwtEvents.Create();
            });

        services.AddAuthorizationBuilder()
            .AddPolicy("Admin", policy => policy.RequireRole("Admin"));
        
        // Behind the Render proxy the connection comes from the proxy, so without this every caller would share
        // one rate limit bucket and the logs would show the proxy's address. Render appends the address it sees
        // to X-Forwarded-For (it does not clear what the client sent), so only the last entry is trusted
        // (ForwardLimit = 1), and only when the connection itself comes from a trusted network: loopback by
        // default (local runs, tests) plus the CIDR ranges in ForwardedHeaders:KnownNetworks (on Render the
        // ForwardedHeaders__KnownNetworks__0 environment variable). A client that talks to the API directly
        // and sends its own X-Forwarded-For is ignored. A malformed range fails at startup.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            foreach (var network in configuration.GetSection("ForwardedHeaders:KnownNetworks").GetChildren())
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network.Value!));
        });

        // At most 5 login attempts, 5 registrations and 5 photo searches per minute from the same IP address, then 429.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Configurable so the end-to-end tests, which log in several members from one IP, can raise it;
            // production keeps the default of 5.
            var loginLimit = configuration.GetValue("RateLimiting:LoginPermitLimit", 5);
            options.AddPolicy("login", context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ClientPartitionKey(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = loginLimit,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            // Same idea as login: a burst of sign-ups from one IP is blocked (429). The limit is
            // configurable so the integration tests, which register many members, can raise it.
            var registerLimit = configuration.GetValue("RateLimiting:RegisterPermitLimit", 5);
            options.AddPolicy("register", context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ClientPartitionKey(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = registerLimit,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            // GET /listings/{id}/translation is public and can spend DeepL characters: 30 requests per minute
            // per IP address, then 429. Configurable so the integration tests are not slowed down.
            var translationLimit = configuration.GetValue("RateLimiting:TranslationPermitLimit", 30);
            options.AddPolicy("translation", context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ClientPartitionKey(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = translationLimit,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            // POST /listings/search/photo is public and runs the CLIP model on every upload: 5 searches per
            // minute per IP address, like login, then 429. Configurable like the login limit; production
            // keeps the default of 5.
            var photoSearchLimit = configuration.GetValue("RateLimiting:PhotoSearchPermitLimit", 5);
            options.AddPolicy("photo-search", context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ClientPartitionKey(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = photoSearchLimit,
                        Window = TimeSpan.FromMinutes(1)
                    }));
        });

        services.AddHandlers(typeof(CampusMarketSetup).Assembly);
        
        // API description for the documentation page (served only in Development, see Program.cs).
        services.AddOpenApi();

        // Background reservation expiry: registered only when enabled, so tests and
        // scenarios that need a quiet host can turn it off through configuration.
        services.AddOptions<ReservationExpiryOptions>()
            .Bind(configuration.GetSection(ReservationExpiryOptions.SectionName));

        // Same default as ReservationExpiryOptions.Enabled when the setting is missing.
        var expiryEnabled = configuration.GetValue(
            $"{ReservationExpiryOptions.SectionName}:{nameof(ReservationExpiryOptions.Enabled)}",
            new ReservationExpiryOptions().Enabled);
        if (expiryEnabled)
            services.AddHostedService<ReservationExpiryService>();

        // Listing expiry: how long a listing stays published (Listings:ExpiryDays, used by publish and
        // renew) and the background service that expires them (ListingExpiry, off in the tests).
        services.AddOptions<ListingOptions>()
            .Bind(configuration.GetSection(ListingOptions.SectionName))
            .Validate(o => o.ExpiryDays >= 1, "Listings:ExpiryDays must be at least 1.")
            .ValidateOnStart();
        services.AddOptions<ListingExpiryOptions>()
            .Bind(configuration.GetSection(ListingExpiryOptions.SectionName));

        var listingExpiryEnabled = configuration.GetValue(
            $"{ListingExpiryOptions.SectionName}:{nameof(ListingExpiryOptions.Enabled)}",
            new ListingExpiryOptions().Enabled);
        if (listingExpiryEnabled)
            services.AddHostedService<ListingExpiryService>();

        // Saved search alerts: the job that tells members about new listings matching their saved
        // searches (SavedSearchAlerts, off in the tests, which run the handler directly).
        services.AddOptions<SavedSearchAlertOptions>()
            .Bind(configuration.GetSection(SavedSearchAlertOptions.SectionName));

        var savedSearchAlertsEnabled = configuration.GetValue(
            $"{SavedSearchAlertOptions.SectionName}:{nameof(SavedSearchAlertOptions.Enabled)}",
            new SavedSearchAlertOptions().Enabled);
        if (savedSearchAlertsEnabled)
            services.AddHostedService<SavedSearchAlertService>();

        // Weekly digest: the job that emails the members who opted in once their week is over
        // (WeeklyDigest, off in the tests, which run the handler directly).
        services.AddOptions<WeeklyDigestOptions>()
            .Bind(configuration.GetSection(WeeklyDigestOptions.SectionName));

        var weeklyDigestEnabled = configuration.GetValue(
            $"{WeeklyDigestOptions.SectionName}:{nameof(WeeklyDigestOptions.Enabled)}",
            new WeeklyDigestOptions().Enabled);
        if (weeklyDigestEnabled)
            services.AddHostedService<WeeklyDigestService>();

        AddImageGeneration(services, configuration);
        AddTranslation(services, configuration);
        services.AddCampusMarketSearch(configuration);

        // Stripe paid promotions: both secrets are only read from env vars (Stripe__SecretKey,
        // Stripe__WebhookSecret) at runtime through the options; the wrappers are singletons.
        services.AddOptions<StripeOptions>().Bind(configuration.GetSection(StripeOptions.SectionName));
        services.AddSingleton<IStripeCheckoutSessionCreator, StripeCheckoutSessionCreator>();
        services.AddSingleton<IStripeWebhookVerifier, StripeWebhookVerifier>();

        // Web Push: the VAPID keys only come from configuration or env vars (Push__VapidPublicKey,
        // Push__VapidPrivateKey, Push__VapidSubject); without them the feature is off. The short timeout
        // bounds how long sending a chat message can wait for a slow push service.
        services.AddOptions<PushOptions>().Bind(configuration.GetSection(PushOptions.SectionName));
        services.AddHttpClient<IPushSender, WebPushSender>(client => client.Timeout = TimeSpan.FromSeconds(5));
        services.AddScoped<IPushSubscriptionRepository, EfPushSubscriptionRepository>();
        services.AddScoped<PushNotifier>();

        // Enums are sent as text in JSON ("Active"), not as numbers (1)
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        // Email sender: Brevo HTTP API when Email__ApiKey is set (used on Render free,
        // where outbound SMTP ports are blocked); SMTP when Email:Host is set
        // (e.g. Mailpit on docker compose); otherwise a logger-only sender so the API
        // runs without SMTP in dev and in tests. The Brevo API key and the SMTP
        // username/password are read from env vars by the senders themselves; they
        // must never be in appsettings.*.json.
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.SectionName);
        services.AddOptions<FrontendOptions>().BindConfiguration(FrontendOptions.SectionName);
        var brevoApiKey = Environment.GetEnvironmentVariable("Email__ApiKey");
        var emailHost = configuration[$"{EmailOptions.SectionName}:{nameof(EmailOptions.Host)}"];
        if (!string.IsNullOrWhiteSpace(brevoApiKey))
        {
            services.AddHttpClient<IEmailSender, BrevoEmailSender>(client =>
                client.BaseAddress = new Uri("https://api.brevo.com/"));
        }
        else if (!string.IsNullOrWhiteSpace(emailHost))
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, LoggingEmailSender>();

        // GET /health: the API is up and can reach the database.
        services.AddHealthChecks()
            .AddDbContextCheck<CampusMarketDbContext>(tags: ["ready"])
            .AddCheck<MlModelsHealthCheck>("ml-models", tags: ["ready"]);
        services.AddOutputCache();
        // For ListingIndexService (Infrastructure), which clears the cached search results through Common.
        services.AddSingleton<IListingsCache, ListingsCache>();

        // The web frontend runs on another origin (Vite on :5173 in development),
        // so the browser needs CORS. Only the origins in Cors:AllowedOrigins are allowed;
        // the access token goes in the Authorization header, and the refresh cookie is only used same-origin
        // (the SPA is served by the API, the Vite server proxies /api), so no cross-origin cookies (no AllowCredentials).
        // GetChildren instead of Get<string[]>() ?? []: a missing section simply gives no origins.
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").GetChildren()
            .Select(origin => origin.Value!)
            .ToArray();
        services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy => policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Location")));

        return services;
    }

    // Rate limit partition: the IP address of the caller, "unknown" when the server does not know it.
    internal static string ClientPartitionKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    // Translation of the listings. DEEPL_API_KEY (an environment variable on Render, never a committed file)
    // selects DeepLTranslator, on api-free.deepl.com for a key ending with ":fx" and on api.deepl.com otherwise.
    // Without a key: FakeTranslator ("[EN] " prefix) in Development and in the tests, and in Production a
    // translator that always says "unavailable" (503 Translation.Unavailable), so the app still starts.
    // The background service (English translation after publish and update) runs unless
    // Translation:BackgroundEnabled is false (the tests).
    internal static void AddTranslation(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TranslationOptions>().Bind(configuration.GetSection(TranslationOptions.SectionName));
        services.AddSingleton<ITranslationQueue, TranslationQueue>();

        var apiKey = configuration["DEEPL_API_KEY"];
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            var key = apiKey.Trim();
            services.AddHttpClient(nameof(DeepLTranslator), client =>
                client.BaseAddress = new Uri(DeepLTranslator.BaseAddressFor(key)));
            services.AddSingleton<ITranslator>(sp =>
                new DeepLTranslator(sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(DeepLTranslator)), key,
                    sp.GetRequiredService<ILogger<DeepLTranslator>>()));
        }
        else
            services.AddSingleton<ITranslator>(sp => sp.GetRequiredService<IHostEnvironment>().IsProduction()
                ? new UnavailableTranslator()
                : new FakeTranslator());

        var options = new TranslationOptions();
        configuration.GetSection(TranslationOptions.SectionName).Bind(options);
        if (options.BackgroundEnabled)
        {
            services.AddHostedService<TranslationService>();
            services.AddHostedService<TranslationBackfillService>();
        }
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

    // Generated images for listings without photos: the SVG by default, an image model when
    // ImageGeneration:Provider is "Ollama" (local) or "Cloudflare" (Workers AI, on Render); both fall back
    // to the SVG. Cloudflare without AccountId/ApiToken in the environment uses the SVG and logs a warning
    // at start. The background service only runs when ImageGeneration:Enabled is true (the tests turn it off
    // to keep the host quiet).
    private static void AddImageGeneration(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(ImageGenerationOptions.SectionName);
        services.AddOptions<ImageGenerationOptions>()
            .Bind(section)
            .Validate(o => o.Provider is ImageGenerationOptions.SvgProvider or ImageGenerationOptions.OllamaProvider
                    or ImageGenerationOptions.CloudflareProvider,
                "ImageGeneration:Provider must be Svg, Ollama or Cloudflare.")
            .Validate(o => o.DailyLimit >= 0, "ImageGeneration:DailyLimit must not be negative.")
            .ValidateOnStart();

        services.AddSingleton<IImageGenerationQueue, ImageGenerationQueue>();
        services.AddSingleton<DailyImageLimit>();
        services.AddSingleton<SvgImageGenerator>();
        services.AddSingleton<IFallbackImageGenerator>(sp => sp.GetRequiredService<SvgImageGenerator>());

        var options = new ImageGenerationOptions();
        section.Bind(options);
        var cloudflare = options.Cloudflare;
        if (options.Provider == ImageGenerationOptions.OllamaProvider)
        {
            services.AddSingleton<IIllustrationPromptWriter, SimplePromptWriter>();
            services.AddHttpClient<IImageGenerator, OllamaImageGenerator>(client =>
            {
                client.BaseAddress = new Uri(options.Ollama.BaseUrl.TrimEnd('/') + "/");
                client.Timeout = TimeSpan.FromSeconds(options.Ollama.TimeoutSeconds);
            });
        }
        else if (options.Provider == ImageGenerationOptions.CloudflareProvider && cloudflare.HasCredentials)
        {
            if (cloudflare.UseTextModel)
                services.AddHttpClient<IIllustrationPromptWriter, CloudflarePromptWriter>(client =>
                    ConfigureCloudflare(client, cloudflare, cloudflare.TextTimeoutSeconds));
            else
                services.AddSingleton<IIllustrationPromptWriter, SimplePromptWriter>();

            services.AddHttpClient<IImageGenerator, CloudflareImageGenerator>(client =>
                ConfigureCloudflare(client, cloudflare, cloudflare.TimeoutSeconds));
        }
        else
        {
            if (options.Provider == ImageGenerationOptions.CloudflareProvider)
                services.AddHostedService<MissingCloudflareKeyWarning>();
            services.AddSingleton<IIllustrationPromptWriter, SimplePromptWriter>();
            services.AddSingleton<IImageGenerator>(sp => sp.GetRequiredService<SvgImageGenerator>());
        }

        if (options.Enabled)
            services.AddHostedService<ImageGenerationService>();
    }

    private static void ConfigureCloudflare(HttpClient client, CloudflareImageOptions cloudflare, int timeoutSeconds)
    {
        client.BaseAddress = new Uri(cloudflare.BaseUrl.TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", cloudflare.ApiToken);
    }

    // Fails fast in Production when the JWT signing key is missing or too short,
    // when the PostgreSQL connection string (ConnectionStrings__CampusMarket) is missing,
    // or when the SMTP sender is used without TLS. Dev and Test keep their own
    // keys and connection strings (appsettings.Development.json / the integration-test
    // factory) and talk to Mailpit without TLS, so these checks are production-only.
    public static WebApplication ValidateCampusMarketProductionConfiguration(this WebApplication app)
    {
        if (!app.Environment.IsProduction())
            return app;

        var key = app.Configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < MinJwtKeyLength)
        {
            throw new InvalidOperationException(
                $"Jwt:Key is missing or shorter than {MinJwtKeyLength} characters. " +
                "Set the Jwt__Key environment variable to a random value of at least " +
                $"{MinJwtKeyLength} characters before starting the API in Production.");
        }

        var connectionString = app.Configuration.GetConnectionString("CampusMarket");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:CampusMarket is missing. " +
                "Set the ConnectionStrings__CampusMarket environment variable to a PostgreSQL connection string " +
                "in key/value form (Host=...;Database=...;Username=...;Password=...;SSL Mode=Require), " +
                "not a postgresql:// URL, before starting the API in Production.");
        }

        var emailHost = app.Configuration[$"{EmailOptions.SectionName}:{nameof(EmailOptions.Host)}"];
        if (!string.IsNullOrWhiteSpace(emailHost))
        {
            var useSsl = app.Configuration.GetValue($"{EmailOptions.SectionName}:{nameof(EmailOptions.UseSsl)}", true);
            if (!useSsl)
            {
                throw new InvalidOperationException(
                    $"{EmailOptions.SectionName}:{nameof(EmailOptions.UseSsl)} must be true in Production when an SMTP host is configured. " +
                    $"Set the {EmailOptions.SectionName}__{nameof(EmailOptions.UseSsl)} environment variable to true (STARTTLS on port 587) " +
                    "before starting the API in Production.");
            }
        }

        // Photo storage: Supabase is set on Render by the three Storage__S3__* env vars plus the Storage:S3
        // config section. Not a fail-fast (a demo deployment can still run on local disk), only a warning,
        // because the container's filesystem is wiped on every Render deploy: uploaded and generated photos
        // are lost then. Logged once at startup through LoggerMessage.Define, so no allocation per request.
        var s3ServiceUrl = app.Configuration[$"{S3PhotoStorageOptions.SectionName}:{nameof(S3PhotoStorageOptions.ServiceUrl)}"];
        var s3AccessKey = Environment.GetEnvironmentVariable("Storage__S3__AccessKey");
        var s3SecretKey = Environment.GetEnvironmentVariable("Storage__S3__SecretKey");
        if (string.IsNullOrWhiteSpace(s3ServiceUrl)
            || string.IsNullOrWhiteSpace(s3AccessKey)
            || string.IsNullOrWhiteSpace(s3SecretKey))
        {
            var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("CampusMarket.Storage");
            LogLocalStorageInProduction(logger, null);
        }

        return app;
    }

    // One pre-formatted message, so the hot path (none for a startup warning, but the convention keeps
    // Sonar's "use LoggerMessage for expensive arguments" rule happy) avoids boxing on every log call.
    private static readonly Action<ILogger, Exception?> LogLocalStorageInProduction = LoggerMessage.Define(
        LogLevel.Warning,
        new EventId(1, nameof(LogLocalStorageInProduction)),
        "Photo storage is local disk in Production (Storage:S3 is not configured). " +
        "Photos will be lost on every deploy. Set Storage:S3:ServiceUrl, Storage:S3:Region, " +
        "Storage:S3:Bucket and Storage:S3:PublicBaseUrl, and the Storage__S3__AccessKey / " +
        "Storage__S3__SecretKey environment variables.");

    private const int MinJwtKeyLength = 32;

    public static WebApplication EnsureCampusMarketDatabase(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CampusMarketDbContext>();
        db.Database.Migrate();

        SeedAdmin(scope.ServiceProvider, db, app.Configuration);
        SeedDemoDataIfRequested(scope.ServiceProvider, db, app.Configuration);

        return app;
    }

    // Creates a default Admin when Seed:AdminEmail is set (only in appsettings.Development.json).
    private static void SeedAdmin(IServiceProvider services, CampusMarketDbContext db, IConfiguration config)
    {
        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return;

        // Same normalization as Register (trim + lower case), so the lookup matches the stored email.
        var adminEmail = Email.Create(email);
        if (adminEmail.IsFailure)
            return;

        if (db.Members.AsEnumerable().Any(m => m.Email == adminEmail.Value))
            return;

        var hasher = services.GetRequiredService<IPasswordHasher>();
        var clock = services.GetRequiredService<TimeProvider>();

        var admin = Member.Register("Admin", adminEmail.Value.Value, hasher.Hash(password), clock.GetUtcNow(), MemberRole.Admin);
        if (admin.IsFailure)
            return;

        db.Members.Add(admin.Value);
        db.SaveChanges();
    }

    private const int MinDemoPasswordLength = 8;

    // Idempotent demo seed: only runs when Seed:DemoData is "true" AND no demo
    // listings have been seeded yet. The member table may already hold rows (an
    // Admin created by SeedAdmin, or a real sign-up) — the demo listings still
    // seed next to them. Safe to leave wired across restarts: a redeploy on
    // Render keeps the PostgreSQL data, so only the first start ever seeds,
    // and every later start is a no-op. Off by default; tests leave
    // Seed:DemoData unset.
    private static void SeedDemoDataIfRequested(IServiceProvider services, CampusMarketDbContext db, IConfiguration config)
    {
        if (!config.GetValue("Seed:DemoData", false))
            return;

        // Only the listing table drives idempotency: a stray member (Admin or
        // a real sign-up) must NOT block the demo catalog, which is the Render
        // regression this skip condition used to cause.
        if (db.Listings.Any())
            return;

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("CampusMarket.DemoSeed");
        var clock = services.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();

        // Seed the demo listings even when the password env var is unusable, so
        // a fresh Render instance has something to browse; the listings then
        // all belong to one orphan seller id, which is fine because nobody can
        // log in as that account.
        var sellerIds = TrySeedDemoMembers(logger, services, db, config, now);
        var seededMemberCount = sellerIds.Count;
        if (sellerIds.Count == 0)
            sellerIds.Add(Guid.NewGuid());

        var listings = DemoListings.BuildListings(sellerIds, now);
        foreach (var listing in listings)
            db.Listings.Add(listing);

        db.SaveChanges();
        
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Demo seed: {MemberCount} members, {ListingCount} listings", seededMemberCount, listings.Count);
        }
    }

    // Returns the ids of the demo members that were added for seeding when
    // Seed:DemoPassword is at least MinDemoPasswordLength characters; an empty
    // list (with a warning in the log) when the env var is missing or too
    // short. Demo members whose email already exists in the database are
    // skipped, so the seed stays idempotent when other startup code (SeedAdmin)
    // reserves an overlapping email. Demo members are ALWAYS created with the
    // Student role — never Admin.
    private static List<Guid> TrySeedDemoMembers(ILogger logger, IServiceProvider services, CampusMarketDbContext db, IConfiguration config, DateTimeOffset now)
    {
        var password = config["Seed:DemoPassword"];

        if (string.IsNullOrEmpty(password) || password.Length < MinDemoPasswordLength)
        {
            logger.LogWarning(
                "{Variable} is missing or shorter than {MinLength} characters; seeding the demo listings without any demo members. " +
                "Set the Seed__DemoPassword environment variable to a value of at least that length to enable sign-in as a demo student.",
                "Seed:DemoPassword", MinDemoPasswordLength);
            return [];
        }

        var hasher = services.GetRequiredService<IPasswordHasher>();
        var members = DemoListings.BuildMembers(hasher, password, now);

        // Pre-load existing emails so a pre-seeded Admin (or any other row)
        // with a colliding address does not fail the SaveChanges on the
        // unique email index.
        var existingEmails = new HashSet<string>(
            db.Members.AsEnumerable().Select(m => m.Email.Value),
            StringComparer.Ordinal);

        var ids = new List<Guid>(members.Count);
        foreach (var member in members)
        {
            if (!existingEmails.Add(member.Email.Value))
                continue;
            db.Members.Add(member);
            ids.Add(member.Id);
        }
        return ids;
    }

    public static IEndpointRouteBuilder MapCampusMarket(this IEndpointRouteBuilder app)
    {
        // GET / is NOT mapped here on purpose: UseDefaultFiles + UseStaticFiles
        // serve wwwroot/index.html for the root in Production (the React SPA on
        // Render). An endpoint on "/" would win over the static files middleware.
        // When wwwroot is missing (tests, dotnet run without a frontend build)
        // the SPA fallback in Program.cs returns 404 for "/", which is fine.

        // All endpoints live under /api/v1; each group is created in its own *Endpoints class
        var api = app.MapGroup("/api/v1");
        api.MapListingsEndpoints();
        api.MapMembersEndpoints();
        api.MapAuthEndpoints();
        api.MapFavoritesEndpoints();
        api.MapModerationEndpoints();
        api.MapReviewsEndpoints();
        api.MapAdminEndpoints();
        api.MapConversationsEndpoints();
        api.MapOffersEndpoints();
        api.MapBlocksEndpoints();
        api.MapViewsEndpoints();
        api.MapPhotosEndpoints();
        api.MapNotificationsEndpoints();
        api.MapCategoriesEndpoints();
        api.MapPickupPointsEndpoints();
        api.MapPaymentsEndpoints();
        api.MapPushEndpoints();
        api.MapSavedSearchesEndpoints();
        api.MapWeeklyDigestEndpoints();

        return app;
    }
}
