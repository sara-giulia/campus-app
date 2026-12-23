using CampusMarket.Api.Common.Email;
using CampusMarket.Api.Common.Help;
using CampusMarket.Api.Common.Payments;
using CampusMarket.Api.Common.Push;
using CampusMarket.Api.Domain.Push;
using CampusMarket.Api.Features.Push;
using CampusMarket.Api.Infrastructure.Help;
using CampusMarket.Api.Infrastructure.Mailing;
using CampusMarket.Api.Infrastructure.Payments;
using CampusMarket.Api.Infrastructure.Persistence;
using CampusMarket.Api.Infrastructure.Push;

namespace CampusMarket.Api;

// Third-party integrations: Stripe for paid promotions, Web Push for chat
// notifications, and the email sender (Brevo HTTP API in Production, SMTP
// in docker compose, logger-only in tests). Every secret is read at runtime
// from environment variables through the options, never from a committed
// configuration file.
public static partial class CampusMarketSetup
{
    // Stripe paid promotions: both secrets are only read from env vars (Stripe__SecretKey,
    // Stripe__WebhookSecret) at runtime through the options; the wrappers are singletons.
    internal static IServiceCollection AddCampusMarketPayments(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StripeOptions>().Bind(configuration.GetSection(StripeOptions.SectionName));
        services.AddSingleton<IStripeCheckoutSessionCreator, StripeCheckoutSessionCreator>();
        services.AddSingleton<IStripeWebhookVerifier, StripeWebhookVerifier>();
        return services;
    }

    // Web Push: the VAPID keys only come from configuration or env vars (Push__VapidPublicKey,
    // Push__VapidPrivateKey, Push__VapidSubject); without them the feature is off. The short timeout
    // bounds how long sending a chat message can wait for a slow push service.
    internal static IServiceCollection AddCampusMarketPush(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<PushOptions>().Bind(configuration.GetSection(PushOptions.SectionName));
        services.AddHttpClient<IPushSender, WebPushSender>(client => client.Timeout = TimeSpan.FromSeconds(5));
        services.AddScoped<IPushSubscriptionRepository, EfPushSubscriptionRepository>();
        services.AddScoped<PushNotifier>();
        return services;
    }

    // Email sender: Brevo HTTP API when Email__ApiKey is set (used on Render free,
    // where outbound SMTP ports are blocked); SMTP when Email:Host is set
    // (e.g. Mailpit on docker compose); otherwise a logger-only sender so the API
    // runs without SMTP in dev and in tests. The Brevo API key and the SMTP
    // username/password are read from env vars by the senders themselves; they
    // must never be in appsettings.*.json.
    internal static IServiceCollection AddCampusMarketEmail(this IServiceCollection services, IConfiguration configuration)
    {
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

        return services;
    }

    // Chat help assistant over Google Gemini. The API key is only read at runtime through the
    // options (Gemini__ApiKey env var, or user secrets in Development). The HttpClient targets
    // the public v1beta endpoint with a short timeout, so a slow Gemini answer cannot stall a
    // request thread for long; the handler catches HttpRequestException and returns a 503.
    internal static IServiceCollection AddCampusMarketHelp(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AgentOptions>().Bind(configuration.GetSection(AgentOptions.SectionName));
        services.AddHttpClient<ICampusMarketAgent, GeminiAgent>(client =>
        {
            client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        return services;
    }
}
