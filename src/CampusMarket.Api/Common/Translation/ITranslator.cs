namespace CampusMarket.Api.Common.Translation;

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
