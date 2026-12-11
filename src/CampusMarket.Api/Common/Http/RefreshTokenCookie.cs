using CampusMarket.Api.Domain.Members;

namespace CampusMarket.Api.Common.Http;

// The refresh token travels only in this cookie, never in a JSON body, so scripts of the page cannot read it.
// CSRF: SameSite=Strict keeps the browser from sending it with a request that another site started, and the
// token is read only when the request also has the GuardHeader, which an HTML form cannot add and another
// origin can add only after a CORS preflight (which never allows credentials here).
public static class RefreshTokenCookie
{
    public const string Name = "campusmarket_refresh";

    // The cookie is sent only to the auth routes (refresh and logout read it), not with every API call.
    public const string Path = "/api/v1/auth";

    public const string GuardHeader = "X-CampusMarket-Auth";

    public static void Append(HttpContext context, string refreshToken)
    {
        var options = Options(context);
        options.MaxAge = RefreshToken.Lifetime;
        context.Response.Cookies.Append(Name, refreshToken, options);
    }

    public static void Delete(HttpContext context) =>
        context.Response.Cookies.Delete(Name, Options(context));

    public static bool HasGuardHeader(HttpRequest request) => request.Headers.ContainsKey(GuardHeader);

    // Empty without the cookie or without the guard header: the handlers answer that like an unknown token.
    public static string Read(HttpRequest request) =>
        HasGuardHeader(request) ? request.Cookies[Name] ?? string.Empty : string.Empty;

    // Secure is always true outside Development; in Development the API is served on plain http (Vite proxy on
    // http://localhost), where a Secure cookie would never be sent back. Sonar S2092 cannot see that, so it is
    // suppressed on the lines it reports (the creation and the Secure assignment).
    private static CookieOptions Options(HttpContext context) => new() // NOSONAR S2092
    {
        HttpOnly = true,
        Secure = !context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment(), // NOSONAR S2092
        SameSite = SameSiteMode.Strict,
        Path = Path
    };
}
