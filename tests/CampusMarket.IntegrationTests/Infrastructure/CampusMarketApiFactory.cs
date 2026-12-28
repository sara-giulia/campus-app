using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pgvector.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Infrastructure;

// AddDbContext with an options lambda registers both DbContextOptions<T> and IDbContextOptionsConfiguration<T>: remove both.
public sealed class CampusMarketApiFactory : WebApplicationFactory<Program>
{
    // Each factory has its own database on the shared PostgreSQL container; the app creates it with Migrate() at startup.
    // Copies made with WithWebHostBuilder run ConfigureWebHost of this instance, so they use the same database.
    private readonly string _database = $"campusmarket_test_{Guid.NewGuid():N}";

    // Uploaded photos go to a temp folder of this factory, never into the source tree.
    public string PhotosPath { get; } = Path.Combine(Path.GetTempPath(), $"campusmarket-photos-{Guid.NewGuid()}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Storage:PhotosPath", PhotosPath);
        builder.UseSetting("Seed:AdminEmail", "");
        builder.UseSetting("Jwt:Key", TestTokens.Key);
        // The Production guard rejects a missing / dev-prefixed / short pickup token secret at startup
        // (ValidateCampusMarketProductionConfiguration). Tests never exercise the real QR flow in Prod
        // mode, so a fixed non-"dev-" random-looking string long enough to pass the check is enough.
        builder.UseSetting("PickupToken:Secret", "integration-test-pickup-token-secret-32chars");
        // The Production check needs a connection string; the DbContext itself is re-registered below on the same database.
        builder.UseSetting("ConnectionStrings:CampusMarket", SharedPostgres.ConnectionStringFor(_database));
        // The reservation expiry background service must not run during tests.
        builder.UseSetting("ReservationExpiry:Enabled", "false");
        // Nor the listing expiry background service.
        builder.UseSetting("ListingExpiry:Enabled", "false");
        // Nor the saved search alerts; SavedSearchAlertServiceTests turns them on.
        builder.UseSetting("SavedSearchAlerts:Enabled", "false");
        // Nor the weekly digest; WeeklyDigestServiceTests turns it on.
        builder.UseSetting("WeeklyDigest:Enabled", "false");
        // The image generation background service must not run during tests either; GeneratedImagesTests turns it on.
        builder.UseSetting("ImageGeneration:Enabled", "false");
        // The background English translation must not run during tests either.
        builder.UseSetting("Translation:BackgroundEnabled", "false");
        // The retraining watchdog and the in-process executor must not run during tests either; the retraining
        // tests turn them on through UseRetraining (base appsettings.json has Enabled: true).
        builder.UseSetting("Ml:Retraining:Enabled", "false");
        // The real embedding model is never loaded in tests; SearchByMeaningTests registers a fake embedder.
        builder.UseSetting("SemanticSearch:Enabled", "false");
        // The real photo model is never loaded unless a test asks for it; SuggestPhotoCategoryTests uses a fake.
        builder.UseSetting("Ml:PhotoCategory:Enabled", "false");
        // Tests register many members; the real limit is tested on purpose in RegisterRateLimitTests.
        builder.UseSetting("RateLimiting:RegisterPermitLimit", "1000");
        builder.UseSetting("RateLimiting:TranslationPermitLimit", "100000");
        // Stripe is only configured in Production (keys live in env vars on Render). The tests set
        // a non-empty secret so the PromoteListing handler does not short-circuit on Payment.StripeNotConfigured.
        builder.UseSetting("Stripe:SecretKey", "sk_test_integration");
        builder.UseSetting("Stripe:WebhookSecret", "whsec_integration");
        builder.UseSetting("Stripe:PromotionDays", "7");
        builder.UseSetting("Stripe:PromotionAmountMinor", "1000");
        builder.UseSetting("Stripe:Currency", "ron");
        builder.UseSetting("Stripe:SuccessUrl", "http://localhost:5173/my/listings?promoted=1");
        builder.UseSetting("Stripe:CancelUrl", "http://localhost:5173/my/listings?promoted=0");
        // Pin the OG/share base URL for tests. The production appsettings.json now points this at the
        // deployed origin so WhatsApp can fetch it; integration tests still assert against localhost.
        builder.UseSetting("Frontend:BaseUrl", "http://localhost:5173");
        // Push stays off whatever the machine has in Push__* env vars; PushEndpointsTests registers a fake sender.
        builder.UseSetting("Push:VapidPublicKey", "");
        builder.UseSetting("Push:VapidPrivateKey", "");
        builder.UseSetting("Push:VapidSubject", "");
        builder.ConfigureTestServices(services =>
        {
            // Remove the app's PostgreSQL registration, then point the DbContext at this factory's own database.
            services.RemoveAll<DbContextOptions<CampusMarketDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CampusMarketDbContext>>();
            services.AddDbContext<CampusMarketDbContext>(options =>
                options.UseNpgsql(SharedPostgres.ConnectionStringFor(_database), npgsql => npgsql.UseVector()));

            // Stripe stand-ins so the paid-promotion flow runs without a real Stripe account.
            services.RemoveAll<IStripeCheckoutSessionCreator>();
            services.AddSingleton<IStripeCheckoutSessionCreator, FakeStripeCheckoutSessionCreator>();
            services.RemoveAll<IStripeWebhookVerifier>();
            services.AddSingleton<IStripeWebhookVerifier, FakeStripeWebhookVerifier>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
            return;

        SharedPostgres.DropDatabase(_database);

        if (Directory.Exists(PhotosPath))
            Directory.Delete(PhotosPath, recursive: true);
    }
}
