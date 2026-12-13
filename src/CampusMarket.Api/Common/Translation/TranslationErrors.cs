namespace CampusMarket.Api.Common.Translation;

public static class TranslationErrors
{
    public const string UnavailableCode = "Translation.Unavailable";
    // Also a 503 for the client; a separate code so the background services can stop on it.
    public const string QuotaExceededCode = "Translation.QuotaExceeded";
}
