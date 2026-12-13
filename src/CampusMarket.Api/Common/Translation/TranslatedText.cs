namespace CampusMarket.Api.Common.Translation;

// The title and description in the target language, and the language DeepL detected in the original
// (upper case, e.g. "RO", "EN").
public sealed record TranslatedText(string Title, string? Description, string SourceLanguage);
