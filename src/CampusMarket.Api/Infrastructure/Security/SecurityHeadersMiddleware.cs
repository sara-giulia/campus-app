namespace CampusMarket.Api.Infrastructure.Security;

/// <summary>
/// Adds the OWASP security headers to every response. The API and the React SPA share one origin
/// (the Dockerfile copies the frontend into wwwroot), so the strict Content-Security-Policy is only
/// for the JSON paths (/api, /health, /openapi): the OG share page under /api/v1/listings/{id}/og is
/// plain HTML without script or style and works with it too. The SPA pages may run only our own
/// scripts, the inline theme script of frontend/index.html (by its hash) and the Google sign-in script;
/// styles, images, connections and frames are not restricted. /scalar (Development only) has its own
/// inline script, so it gets no script rule: only no plugins, no &lt;base&gt; hijack and no framing.
/// HSTS is sent only in Production: TLS ends at the Render proxy, the browser only sees HTTPS there.
/// The headers are written in OnStarting, because UseExceptionHandler clears the response headers
/// before it writes a 500.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    internal const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
    internal const string DocsContentSecurityPolicy = "object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
    // The hash is of the inline script in frontend/index.html: change them together (a test checks it).
    internal const string PageContentSecurityPolicy =
        "script-src 'self' 'sha256-qya3Jb5Zg2rNkPkocfE5HBQNgwf5FUIHKizDbvYYyus=' https://accounts.google.com/gsi/client; "
        + DocsContentSecurityPolicy;
    internal const string StrictTransportSecurity = "max-age=31536000";

    // CA1861: pass through a static readonly field instead of an array literal.
    private static readonly string[] ApiPrefixes = ["/api", "/health", "/openapi"];

    private readonly bool _sendHsts = environment.IsProduction();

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
            headers.TryAdd("Content-Security-Policy", ContentSecurityPolicyFor(context.Request.Path));
            if (_sendHsts)
                headers.TryAdd("Strict-Transport-Security", StrictTransportSecurity);
            return Task.CompletedTask;
        });

        return next(context);
    }

    private static string ContentSecurityPolicyFor(PathString path)
    {
        if (ApiPrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)))
            return ApiContentSecurityPolicy;

        return path.StartsWithSegments("/scalar", StringComparison.OrdinalIgnoreCase)
            ? DocsContentSecurityPolicy
            : PageContentSecurityPolicy;
    }
}
