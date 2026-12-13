using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Common.Listings;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Features.Listings.ExpireListings;
using CampusMarket.Api.Features.Listings.ExpireReservations;
using CampusMarket.Api.Features.Listings.GetListingTranslation;
using CampusMarket.Api.Features.Photos.GenerateListingImage;
using CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;
using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;
using CampusMarket.Api.Infrastructure.Images;
using CampusMarket.Api.Infrastructure.Translation;

namespace CampusMarket.Api;

// Background jobs: everything that runs on its own timer inside the host —
// reservation expiry, listing expiry, saved-search alerts, weekly digests —
// plus the image generation and translation stacks (both have their own
// hosted service and HTTP client). Every job is behind an Enabled flag so
// the tests can keep the host quiet.
public static partial class CampusMarketSetup
{
    internal static IServiceCollection AddCampusMarketJobs(this IServiceCollection services, IConfiguration configuration)
    {
        AddReservationExpiry(services, configuration);
        AddListingExpiry(services, configuration);
        AddSavedSearchAlerts(services, configuration);
        AddWeeklyDigest(services, configuration);
        return services;
    }

    // Background reservation expiry: registered only when enabled, so tests and
    // scenarios that need a quiet host can turn it off through configuration.
    private static void AddReservationExpiry(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ReservationExpiryOptions>()
            .Bind(configuration.GetSection(ReservationExpiryOptions.SectionName));

        // Same default as ReservationExpiryOptions.Enabled when the setting is missing.
        var enabled = configuration.GetValue(
            $"{ReservationExpiryOptions.SectionName}:{nameof(ReservationExpiryOptions.Enabled)}",
            new ReservationExpiryOptions().Enabled);
        if (enabled)
            services.AddHostedService<ReservationExpiryService>();
    }

    // Listing expiry: how long a listing stays published (Listings:ExpiryDays, used by publish and
    // renew) and the background service that expires them (ListingExpiry, off in the tests).
    private static void AddListingExpiry(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ListingOptions>()
            .Bind(configuration.GetSection(ListingOptions.SectionName))
            .Validate(o => o.ExpiryDays >= 1, "Listings:ExpiryDays must be at least 1.")
            .ValidateOnStart();
        services.AddOptions<ListingExpiryOptions>()
            .Bind(configuration.GetSection(ListingExpiryOptions.SectionName));

        var enabled = configuration.GetValue(
            $"{ListingExpiryOptions.SectionName}:{nameof(ListingExpiryOptions.Enabled)}",
            new ListingExpiryOptions().Enabled);
        if (enabled)
            services.AddHostedService<ListingExpiryService>();
    }

    // Saved search alerts: the job that tells members about new listings matching their saved
    // searches (SavedSearchAlerts, off in the tests, which run the handler directly).
    private static void AddSavedSearchAlerts(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SavedSearchAlertOptions>()
            .Bind(configuration.GetSection(SavedSearchAlertOptions.SectionName));

        var enabled = configuration.GetValue(
            $"{SavedSearchAlertOptions.SectionName}:{nameof(SavedSearchAlertOptions.Enabled)}",
            new SavedSearchAlertOptions().Enabled);
        if (enabled)
            services.AddHostedService<SavedSearchAlertService>();
    }

    // Weekly digest: the job that emails the members who opted in once their week is over
    // (WeeklyDigest, off in the tests, which run the handler directly).
    private static void AddWeeklyDigest(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<WeeklyDigestOptions>()
            .Bind(configuration.GetSection(WeeklyDigestOptions.SectionName));

        var enabled = configuration.GetValue(
            $"{WeeklyDigestOptions.SectionName}:{nameof(WeeklyDigestOptions.Enabled)}",
            new WeeklyDigestOptions().Enabled);
        if (enabled)
            services.AddHostedService<WeeklyDigestService>();
    }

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
        if (options.IsBackgroundEnabled)
        {
            services.AddHostedService<TranslationService>();
            services.AddHostedService<TranslationBackfillService>();
        }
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
}
