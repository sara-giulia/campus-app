namespace CampusMarket.Api.Infrastructure.Logging;

public static class LoggingExtensions
{
    /// <summary>
    /// In Production the console writes one JSON object per line (built-in JSON formatter), with the logging scopes
    /// (so the CorrelationId) on every line. Other environments keep the readable console logs.
    /// Nothing here logs request bodies, tokens or passwords.
    /// </summary>
    public static ILoggingBuilder AddCampusMarketLogging(this ILoggingBuilder logging, IHostEnvironment environment)
    {
        if (environment.IsProduction())
        {
            logging.AddJsonConsole(options =>
            {
                options.IncludeScopes = true;
                options.UseUtcTimestamp = true;
                options.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z' ";
            });
        }

        return logging;
    }
}
