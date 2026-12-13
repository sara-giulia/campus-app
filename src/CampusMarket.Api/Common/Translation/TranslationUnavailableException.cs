namespace CampusMarket.Api.Common.Translation;

public sealed class TranslationUnavailableException(string message, Exception? inner = null, bool isQuotaExceeded = false)
    : Exception(message, inner)
{
    // DeepL answered 456: the monthly character quota is used up. Nothing can be translated until it resets,
    // so the background services stop instead of trying every listing.
    public bool IsQuotaExceeded { get; } = isQuotaExceeded;
}
