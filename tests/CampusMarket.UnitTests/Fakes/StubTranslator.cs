using CampusMarket.Api.Common.Translation;

namespace CampusMarket.UnitTests.Fakes;

// The translator of the handler and background tests: counts the calls, answers "EN: " + the text with the
// configured source language, or throws what Failure says for that call (1 = the first call).
public sealed class StubTranslator : ITranslator
{
    public List<(string Title, string? Description, string Target)> Calls { get; } = new();

    public int CallCount => Calls.Count;

    public string SourceLanguage { get; set; } = "RO";

    public Func<int, Exception?>? Failure { get; set; }

    public Task<TranslatedText> TranslateAsync(
        string title, string? description, string targetLanguage, CancellationToken ct = default)
    {
        Calls.Add((title, description, targetLanguage));
        var failure = Failure?.Invoke(Calls.Count);
        if (failure is not null)
            throw failure;

        return Task.FromResult(new TranslatedText(
            "EN: " + title, description is null ? null : "EN: " + description, SourceLanguage));
    }
}
