using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace CampusMarket.Api;

// Edge-of-the-API protection: trusting the Render proxy's X-Forwarded-For so
// the rate limiter and logs see the real client IP, and per-IP fixed-window
// limits for the expensive public endpoints (login, register, translation,
// photo search). The partition key is shared with the tests, which assert
// how an IP is translated into a bucket.
public static partial class CampusMarketSetup
{
    internal static IServiceCollection AddCampusMarketSecurity(this IServiceCollection services, IConfiguration configuration)
    {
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
            AddFixedWindowPolicy(options, "login", configuration, "RateLimiting:LoginPermitLimit", 5);
            AddFixedWindowPolicy(options, "register", configuration, "RateLimiting:RegisterPermitLimit", 5);
            AddFixedWindowPolicy(options, "translation", configuration, "RateLimiting:TranslationPermitLimit", 30);
            AddFixedWindowPolicy(options, "photo-search", configuration, "RateLimiting:PhotoSearchPermitLimit", 5);
            // Help chat talks to Gemini, which has a 15/min free-tier ceiling. Cap each IP well below that
            // so one open tab cannot drain the shared quota for everyone else.
            AddFixedWindowPolicy(options, "help-ask", configuration, "RateLimiting:HelpAskPermitLimit", 10);
        });

        return services;
    }

    // One policy = one IP = one bucket. The permit limit is configurable because
    // the end-to-end tests log in or register many members from one IP and would
    // otherwise be throttled; Production keeps the defaults (5 for login/register/
    // photo-search, 30 for translation).
    private static void AddFixedWindowPolicy(
        RateLimiterOptions options,
        string policyName,
        IConfiguration configuration,
        string permitLimitKey,
        int defaultPermitLimit)
    {
        var permitLimit = configuration.GetValue(permitLimitKey, defaultPermitLimit);
        options.AddPolicy(policyName, context =>
            RateLimitPartition.GetFixedWindowLimiter(
                ClientPartitionKey(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromMinutes(1)
                }));
    }

    // Rate limit partition: the IP address of the caller, "unknown" when the server does not know it.
    internal static string ClientPartitionKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
