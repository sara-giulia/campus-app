using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Translation;

namespace CampusMarket.Api.Infrastructure.Translation;

// DeepL REST API (POST /v2/translate). The key is read only from the DEEPL_API_KEY configuration value
// (an environment variable on Render), never from a committed file. A key ending with ":fx" is a Free
// key and works only on api-free.deepl.com; any other key uses api.deepl.com. CampusMarketSetup picks
// the base address when it registers this class.
public sealed class DeepLTranslator(HttpClient httpClient, string apiKey) : ITranslator
{
    public const string FreeBaseAddress = "https://api-free.deepl.com/";
    public const string ProBaseAddress = "https://api.deepl.com/";
    private const string TranslateEndpoint = "v2/translate";

    public static string BaseAddressFor(string apiKey) =>
        apiKey.EndsWith(":fx", StringComparison.Ordinal) ? FreeBaseAddress : ProBaseAddress;

    // DeepL wants a regional variant for English as a target.
    private static string DeepLTarget(string language) =>
        language.Equals("en", StringComparison.OrdinalIgnoreCase) ? "EN-US" : language.ToUpperInvariant();

    public async Task<TranslatedText> TranslateAsync(
        string title, string? description, string targetLanguage, CancellationToken ct = default)
    {
        var texts = string.IsNullOrWhiteSpace(description) ? new[] { title } : [title, description];
        var payload = new DeepLRequest(texts, DeepLTarget(targetLanguage));

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, TranslateEndpoint) { Content = JsonContent.Create(payload) };
            request.Headers.TryAddWithoutValidation("Authorization", $"DeepL-Auth-Key {apiKey}");

            using var response = await httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadFromJsonAsync<DeepLResponse>(ct);
            if (body?.Translations is not { Count: > 0 } translations || translations.Count < texts.Length)
                throw new TranslationUnavailableException("DeepL answered with an unexpected body.");

            return new TranslatedText(
                translations[0].Text,
                texts.Length > 1 ? translations[1].Text : null,
                translations[0].DetectedSourceLanguage ?? string.Empty);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                   && !ct.IsCancellationRequested)
        {
            // 403 wrong key, 456 quota used, 429 too many requests, a timeout: all "unavailable" for the caller.
            throw new TranslationUnavailableException("DeepL could not translate the text.", ex);
        }
    }

    private sealed record DeepLRequest(
        [property: JsonPropertyName("text")] string[] Text,
        [property: JsonPropertyName("target_lang")] string TargetLang);

    private sealed record DeepLResponse(
        [property: JsonPropertyName("translations")] List<DeepLTranslation>? Translations);

    private sealed record DeepLTranslation(
        [property: JsonPropertyName("detected_source_language")] string? DetectedSourceLanguage,
        [property: JsonPropertyName("text")] string Text);
}
