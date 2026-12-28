using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Auth;
using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Common.Pickup;
using CampusMarket.Api.Common.Storage;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Features.Admin;
using CampusMarket.Api.Features.Auth;
using CampusMarket.Api.Features.Blocks;
using CampusMarket.Api.Features.Categories;
using CampusMarket.Api.Features.Conversations;
using CampusMarket.Api.Features.Favorites;
using CampusMarket.Api.Features.Help;
using CampusMarket.Api.Features.Listings;
using CampusMarket.Api.Features.Members;
using CampusMarket.Api.Features.Moderation;
using CampusMarket.Api.Features.Notifications;
using CampusMarket.Api.Features.Offers;
using CampusMarket.Api.Features.Payments;
using CampusMarket.Api.Features.Photos;
using CampusMarket.Api.Features.PickupPoints;
using CampusMarket.Api.Features.Push;
using CampusMarket.Api.Features.Reviews;
using CampusMarket.Api.Features.SavedSearches;
using CampusMarket.Api.Features.Views;
using CampusMarket.Api.Features.WeeklyDigest;
using CampusMarket.Api.Infrastructure.Mailing;
using CampusMarket.Api.Infrastructure.ML;
using CampusMarket.Api.Infrastructure.Pickup;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.Api.Infrastructure.Persistence.Seed;
using CampusMarket.Api.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api;

/// The whole app setup in one place. Program.cs uses it to run the API,
/// and the API tests use it to start the same API on a free port. The
/// registration itself is split across partial files per concern
/// (CampusMarketSetup.Persistence.cs, CampusMarketSetup.Auth.cs, ...);
/// this file keeps only the orchestrator, lifecycle helpers and route map.
public static partial class CampusMarketSetup
{
    public const string FrontendCorsPolicy = "Frontend";

    private const int MinJwtKeyLength = 32;
    private const int MinDemoPasswordLength = 8;

    public static IServiceCollection AddCampusMarket(this IServiceCollection services, IConfiguration configuration)
    {
        // Application clock: tests can replace it with a fake clock
        services.AddSingleton(TimeProvider.System);

        services.AddCampusMarketObservability();
        services.AddCampusMarketOpenTelemetry(configuration);
        services.AddCampusMarketMl(configuration);
        services.AddCampusMarketPersistence(configuration);
        services.AddCampusMarketAuth(configuration);
        services.AddCampusMarketSecurity(configuration);

        services.AddHandlers(typeof(CampusMarketSetup).Assembly);
        services.AddOpenApi();

        services.AddCampusMarketJobs(configuration);

        AddImageGeneration(services, configuration);
        AddTranslation(services, configuration);
        services.AddCampusMarketSearch(configuration);

        services.AddCampusMarketPayments(configuration);
        services.AddCampusMarketPush(configuration);
        services.AddCampusMarketHelp(configuration);

        // Pickup QR tokens: HMAC-signed, short-lived handles that let a buyer confirm the handoff by
        // scanning the seller's QR. The secret must be at least PickupTokenOptions.MinSecretLength chars;
        // the production guard rejects a default or too-short value at startup.
        services.AddOptions<PickupTokenOptions>()
            .Bind(configuration.GetSection(PickupTokenOptions.SectionName))
            .Validate(o => o.LifetimeMinutes > 0, "PickupToken:LifetimeMinutes must be positive.")
            .ValidateOnStart();
        services.AddSingleton<IPickupTokenService, PickupTokenService>();

        // Enums are sent as text in JSON ("Active"), not as numbers (1)
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddCampusMarketEmail(configuration);
        services.AddCampusMarketHealthAndCache(configuration);
        services.AddCampusMarketCors(configuration);

        return services;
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

        var pickupSecret = app.Configuration[$"{PickupTokenOptions.SectionName}:Secret"];
        if (string.IsNullOrWhiteSpace(pickupSecret) || pickupSecret.Length < PickupTokenOptions.MinSecretLength || pickupSecret.StartsWith("dev-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{PickupTokenOptions.SectionName}:Secret is missing, uses the development default, or is shorter than {PickupTokenOptions.MinSecretLength} characters. " +
                $"Set the {PickupTokenOptions.SectionName}__Secret environment variable to a random value of at least " +
                $"{PickupTokenOptions.MinSecretLength} characters before starting the API in Production.");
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
        api.MapHelpEndpoints();

        return app;
    }
}
