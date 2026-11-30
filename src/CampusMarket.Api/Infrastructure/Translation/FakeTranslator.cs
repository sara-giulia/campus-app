using CampusMarket.Api.Common.Translation;

namespace CampusMarket.Api.Infrastructure.Translation;

// Used in Development and in the tests when there is no DEEPL_API_KEY: no network, the text only gets a
// prefix ("[EN] "), and the original is always reported as Romanian (or English when the target is Romanian).
public sealed class FakeTranslator : ITranslator
{
    public Task<TranslatedText> TranslateAsync(
        string title, string? description, string targetLanguage, CancellationToken ct = default)
    {
        var prefix = $"[{targetLanguage.ToUpperInvariant()}] ";
        var source = targetLanguage.Equals("ro", StringComparison.OrdinalIgnoreCase) ? "EN" : "RO";
        return Task.FromResult(new TranslatedText(
            prefix + title,
            string.IsNullOrWhiteSpace(description) ? description : prefix + description,
            source));
    }
}
