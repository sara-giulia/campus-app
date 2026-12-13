using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Common.Translation;

namespace CampusMarket.Api.Infrastructure.Translation;

// DeepL REST API (POST /v2/translate). The key is read only from the DEEPL_API_KEY configuration value
// (an environment variable on Render), never from a committed file, and never written to a log. A key ending
// with ":fx" is a Free key and works only on api-free.deepl.com; any other key uses api.deepl.com.
// CampusMarketSetup picks the base address when it registers this class.
// Every failure (456 quota used, 429 too many requests, 5xx, a wrong key, a timeout) becomes a
// TranslationUnavailableException; only the status code is logged.
public sealed partial class DeepLTranslator(HttpClient httpClient, string apiKey, ILogger<DeepLTranslator> logger) : ITranslator
{
    public const string FreeBaseAddress = "https://api-free.deepl.com/";
    public const string ProBaseAddress = "https://api.deepl.com/";
    private const string TranslateEndpoint = "v2/translate";
    // DeepL's own status for "character quota exceeded".
    private const int QuotaExceededStatus = 456;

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

        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, TranslateEndpoint) { Content = JsonContent.Create(payload) };
            request.Headers.TryAddWithoutValidation("Authorization", $"DeepL-Auth-Key {apiKey}");
            response = await httpClient.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            // Only the exception type: its message is not needed to find the problem and never holds the key.
            LogNoAnswer(logger, ex.GetType().Name);
            throw new TranslationUnavailableException("DeepL did not answer.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                LogRejected(logger, status);
                throw new TranslationUnavailableException(
                    $"DeepL answered {status}.", isQuotaExceeded: status == QuotaExceededStatus);
            }

            DeepLResponse? body;
            try
            {
                body = await response.Content.ReadFromJsonAsync<DeepLResponse>(ct);
            }
            catch (System.Text.Json.JsonException ex)
            {
                LogBadBody(logger);
                throw new TranslationUnavailableException("DeepL answered with an unexpected body.", ex);
            }

            if (body?.Translations is not { Count: > 0 } translations || translations.Count < texts.Length)
            {
                LogBadBody(logger);
                throw new TranslationUnavailableException("DeepL answered with an unexpected body.");
            }

            return new TranslatedText(
                translations[0].Text,
                texts.Length > 1 ? translations[1].Text : null,
                translations[0].DetectedSourceLanguage ?? string.Empty);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DeepL answered HTTP {Status}; nothing was stored")]
    private static partial void LogRejected(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "DeepL did not answer ({ExceptionType}); nothing was stored")]
    private static partial void LogNoAnswer(ILogger logger, string exceptionType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "DeepL answered with an unexpected body; nothing was stored")]
    private static partial void LogBadBody(ILogger logger);

    private sealed record DeepLRequest(
        [property: JsonPropertyName("text")] string[] Text,
        [property: JsonPropertyName("target_lang")] string TargetLang);

    private sealed record DeepLResponse(
        [property: JsonPropertyName("translations")] List<DeepLTranslation>? Translations);

    private sealed record DeepLTranslation(
        [property: JsonPropertyName("detected_source_language")] string? DetectedSourceLanguage,
        [property: JsonPropertyName("text")] string Text);
}
