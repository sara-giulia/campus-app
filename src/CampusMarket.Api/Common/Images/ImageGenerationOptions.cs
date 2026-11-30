namespace CampusMarket.Api.Common.Images;

// "ImageGeneration" section of the configuration.
public sealed class ImageGenerationOptions
{
    public const string SectionName = "ImageGeneration";
    public const string SvgProvider = "Svg";
    public const string OllamaProvider = "Ollama";
    public const string CloudflareProvider = "Cloudflare";

    // Off: no image is generated and the background service does not run.
    public bool Enabled { get; set; } = true;

    // "Svg" (default), "Ollama" (a local model) or "Cloudflare" (Workers AI, free tier, used on Render).
    public string Provider { get; set; } = SvgProvider;

    // How many times per UTC day the image model may be called (the day Cloudflare's free allowance
    // resets), see DailyImageLimit. Past it the API is not called and the listing gets the SVG; it does not
    // wait for the next day. 0: never call the model. Not used by the Svg provider.
    public int DailyLimit { get; set; } = 100;

    public OllamaImageOptions Ollama { get; set; } = new();

    public CloudflareImageOptions Cloudflare { get; set; } = new();
}

// Ollama's OpenAI-compatible endpoint, POST {BaseUrl}/v1/images/generations. Image generation in Ollama
// is experimental, so any failure falls back to the SVG.
public sealed class OllamaImageOptions
{
    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "x/z-image-turbo";
    public int TimeoutSeconds { get; set; } = 120;
}

// Cloudflare Workers AI: POST {BaseUrl}accounts/{AccountId}/ai/run/{model}. AccountId and ApiToken come only
// from the environment (ImageGeneration__Cloudflare__AccountId, ImageGeneration__Cloudflare__ApiToken), never
// from a file in git; without them the SVG is used. FLUX.1 [schnell] (Apache-2.0) draws the picture and,
// when UseTextModel is on, a small Llama writes the English subject of the prompt from the listing.
public sealed class CloudflareImageOptions
{
    public string BaseUrl { get; set; } = "https://api.cloudflare.com/client/v4/";
    public string? AccountId { get; set; }
    public string? ApiToken { get; set; }
    public string ImageModel { get; set; } = "@cf/black-forest-labs/flux-1-schnell";
    // FLUX.1 [schnell] takes 1-8 steps; 4 is its default and costs about 58 of the 10,000 free neurons a day.
    public int Steps { get; set; } = 4;
    public bool UseTextModel { get; set; } = true;
    public string TextModel { get; set; } = "@cf/meta/llama-3.1-8b-instruct";
    public int TimeoutSeconds { get; set; } = 60;
    public int TextTimeoutSeconds { get; set; } = 15;

    public bool HasCredentials => !string.IsNullOrWhiteSpace(AccountId) && !string.IsNullOrWhiteSpace(ApiToken);
}
