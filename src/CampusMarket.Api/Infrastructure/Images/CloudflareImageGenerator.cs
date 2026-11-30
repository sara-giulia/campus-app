using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Images;
using CampusMarket.Api.Domain.Photos;
using Microsoft.Extensions.Options;

namespace CampusMarket.Api.Infrastructure.Images;

// An AI illustration from FLUX.1 [schnell] on Cloudflare Workers AI (free tier: 10,000 neurons a day, no
// card; the model is Apache-2.0, so the pictures can be used freely). The answer is JSON with a base64
// JPEG. Any failure (no network, an error status, a timeout, the free allowance used up, bytes that are
// not an image) gives the SVG, so the listing always gets a picture. The daily limit of the app is checked
// before this is called (GenerateListingImageHandler).
public sealed partial class CloudflareImageGenerator(
    HttpClient httpClient,
    IOptions<ImageGenerationOptions> options,
    IIllustrationPromptWriter promptWriter,
    IFallbackImageGenerator fallback,
    ILogger<CloudflareImageGenerator> logger) : IImageGenerator
{
    public async Task<GeneratedImage> GenerateAsync(ImagePrompt prompt, CancellationToken ct = default)
    {
        var cloudflare = options.Value.Cloudflare;
        try
        {
            var text = await promptWriter.WriteAsync(prompt, ct);
            using var content = Json(new ImageRequest(text, cloudflare.Steps));
            using var response = await httpClient.PostAsync(RunPath(cloudflare, cloudflare.ImageModel), content, ct);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadFromJsonAsync<ImageResponse>(ct);
            var image = Convert.FromBase64String(body?.Result?.Image ?? string.Empty);
            var format = PhotoFormat.Detect(image);
            if (format is not null)
                return new GeneratedImage(image, format);

            LogNotAnImage(logger);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or FormatException or JsonException)
        {
            // TaskCanceledException is the HttpClient timeout here; a real shutdown is checked below.
            ct.ThrowIfCancellationRequested();
            LogFailed(logger, ex);
        }

        return await fallback.GenerateAsync(prompt, ct);
    }

    // "accounts/{AccountId}/ai/run/{model}", relative to BaseUrl. The model keeps its "@" and "/".
    internal static string RunPath(CloudflareImageOptions cloudflare, string model) =>
        $"accounts/{Uri.EscapeDataString(cloudflare.AccountId ?? string.Empty)}/ai/run/{model}";

    // The JSON body with its length, not chunked like PostAsJsonAsync.
    internal static StringContent Json<T>(T value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cloudflare did not return a PNG, JPEG or WebP image; using the SVG")]
    private static partial void LogNotAnImage(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cloudflare image generation failed; using the SVG")]
    private static partial void LogFailed(ILogger logger, Exception exception);

    private sealed record ImageRequest(
        [property: JsonPropertyName("prompt")] string Prompt,
        [property: JsonPropertyName("steps")] int Steps);

    private sealed record ImageResponse([property: JsonPropertyName("result")] ImageResult? Result);

    private sealed record ImageResult([property: JsonPropertyName("image")] string? Image);
}
