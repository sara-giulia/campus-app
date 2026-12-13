using CampusMarket.Api.Common.Translation;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Replaces the translator in a test host: counts the calls, answers "EN: " + the text with the source language
// the test sets, or fails like DeepL (down, or the quota used up). Never reaches DeepL.
public sealed class CountingTranslator : ITranslator
{
    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public string SourceLanguage { get; set; } = "RO";

    public bool Unavailable { get; set; }

    public bool IsQuotaExceeded { get; set; }

    public Task<TranslatedText> TranslateAsync(
        string title, string? description, string targetLanguage, CancellationToken ct = default)
    {
        Interlocked.Increment(ref _calls);
        if (Unavailable || IsQuotaExceeded)
            throw new TranslationUnavailableException("test translator failure", isQuotaExceeded: IsQuotaExceeded);

        return Task.FromResult(new TranslatedText(
            "EN: " + title, description is null ? null : "EN: " + description, SourceLanguage));
    }
}
