namespace CampusMarket.Api.Infrastructure.Logging;

/// <summary>
/// Gives every request an id. It comes from the X-Correlation-Id header when the client sends a valid one
/// (at most <see cref="MaxLength"/> characters: letters, digits, '-' and '_'), otherwise a new one is created.
/// The id is written in every log line of the request (logging scope), used as <c>HttpContext.TraceIdentifier</c>
/// (so it is the <c>traceId</c> of every ProblemDetails) and sent back in the response header.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    public const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var id = Resolve(context.Request.Headers[HeaderName]);

        context.TraceIdentifier = id;

        // OnStarting, not a plain assignment: UseExceptionHandler clears the response headers before it writes the 500.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = id;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
        {
            await next(context);
        }
    }

    /// <summary>The incoming value when it is valid, otherwise a new Guid.</summary>
    public static string Resolve(string? incoming) =>
        IsValid(incoming) ? incoming! : Guid.NewGuid().ToString();

    /// <summary>True for 1 to <see cref="MaxLength"/> characters, only ASCII letters, digits, '-' and '_'.</summary>
    public static bool IsValid(string? value) =>
        !string.IsNullOrEmpty(value)
        && value.Length <= MaxLength
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
