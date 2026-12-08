namespace CampusMarket.Api.Infrastructure.Security;

/// <summary>
/// Adds the OWASP security headers to every response. The API and the React SPA share one origin
/// (the Dockerfile copies the frontend into wwwroot), so the strict Content-Security-Policy is only
/// for the JSON paths (/api, /health, /openapi): the OG share page under /api/v1/listings/{id}/og is
/// plain HTML without script or style and works with it too. The SPA pages and /scalar (Development
/// only) load scripts, styles, Google sign-in and map tiles, so they only get the directives that
/// cannot break them (no plugins, no &lt;base&gt; hijack, no framing).
/// HSTS is sent only in Production: TLS ends at the Render proxy, the browser only sees HTTPS there.
/// The headers are written in OnStarting, because UseExceptionHandler clears the response headers
/// before it writes a 500.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    internal const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
    internal const string PageContentSecurityPolicy = "object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
    internal const string StrictTransportSecurity = "max-age=31536000";

    // CA1861: pass through a static readonly field instead of an array literal.
    private static readonly string[] ApiPrefixes = ["/api", "/health", "/openapi"];

    private readonly bool sendHsts = environment.IsProduction();

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            // TryAdd: a header the endpoint already set wins (the photo endpoint sends its own
            // CSP "default-src 'none'" for the SVG images), the middleware only fills in the missing ones.
            var headers = context.Response.Headers;
            headers.TryAdd("X-Content-Type-Options", "nosniff");
            headers.TryAdd("X-Frame-Options", "DENY");
            headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
            headers.TryAdd("Content-Security-Policy", IsApiPath(context.Request.Path)
                ? ApiContentSecurityPolicy
                : PageContentSecurityPolicy);
            if (sendHsts)
                headers.TryAdd("Strict-Transport-Security", StrictTransportSecurity);
            return Task.CompletedTask;
        });

        return next(context);
    }

    private static bool IsApiPath(PathString path) =>
        ApiPrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));
}
