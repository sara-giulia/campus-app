using CampusMarket.Api.Common.Translation;

namespace CampusMarket.Api.Infrastructure.Translation;

// Production without DEEPL_API_KEY: the app starts, and the translation answers 503 Translation.Unavailable.
public sealed class UnavailableTranslator : ITranslator
{
    public bool IsAvailable => false;

    public Task<TranslatedText> TranslateAsync(
        string title, string? description, string targetLanguage, CancellationToken ct = default) =>
        throw new TranslationUnavailableException("The translation is not configured: DEEPL_API_KEY is not set.");
}
