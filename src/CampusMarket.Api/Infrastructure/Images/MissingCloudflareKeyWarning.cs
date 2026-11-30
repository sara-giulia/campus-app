namespace CampusMarket.Api.Infrastructure.Images;

// ImageGeneration:Provider is "Cloudflare" but ImageGeneration__Cloudflare__AccountId or __ApiToken is not
// set: the app still starts and draws the SVG, and says why once at start.
public sealed partial class MissingCloudflareKeyWarning(ILogger<MissingCloudflareKeyWarning> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        LogMissingKey(logger);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "ImageGeneration:Provider is Cloudflare but ImageGeneration__Cloudflare__AccountId or ApiToken is not set; using the SVG")]
    private static partial void LogMissingKey(ILogger logger);
}
