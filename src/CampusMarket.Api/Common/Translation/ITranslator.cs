namespace CampusMarket.Api.Common.Translation;

// The title and description in the target language, and the language DeepL detected in the original
// (upper case, e.g. "RO", "EN").
public sealed record TranslatedText(string Title, string? Description, string SourceLanguage);

// Translates the text of a listing. The implementation lives in Infrastructure/Translation:
// DeepLTranslator when DEEPL_API_KEY is set, FakeTranslator in Development and tests without a key,
// UnavailableTranslator in Production without a key (every call throws TranslationUnavailableException).
public interface ITranslator
{
    // targetLanguage is a two-letter code ("en", "ro"). Throws TranslationUnavailableException when the
    // translation cannot be made (no key, DeepL down, quota used).
    Task<TranslatedText> TranslateAsync(string title, string? description, string targetLanguage, CancellationToken ct = default);

    // False only for UnavailableTranslator (no key in Production): the startup backfill then does nothing.
    bool IsAvailable => true;
}

public sealed class TranslationUnavailableException(string message, Exception? inner = null, bool isQuotaExceeded = false)
    : Exception(message, inner)
{
    // DeepL answered 456: the monthly character quota is used up. Nothing can be translated until it resets,
    // so the background services stop instead of trying every listing.
    public bool IsQuotaExceeded { get; } = isQuotaExceeded;
}

public static class TranslationErrors
{
    public const string UnavailableCode = "Translation.Unavailable";
    // Also a 503 for the client; a separate code so the background services can stop on it.
    public const string QuotaExceededCode = "Translation.QuotaExceeded";
}
