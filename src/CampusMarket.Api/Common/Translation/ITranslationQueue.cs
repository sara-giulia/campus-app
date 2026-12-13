namespace CampusMarket.Api.Common.Translation;

// The listings waiting for their English translation. Publishing or updating a listing only adds the id
// here and answers at once; a background service (TranslationService) translates them one by one.
public interface ITranslationQueue
{
    // Nothing happens when the background translation is turned off (Translation:BackgroundEnabled).
    void Enqueue(Guid listingId);

    IAsyncEnumerable<Guid> ReadAllAsync();

    void Complete();
}

public sealed class TranslationOptions
{
    public const string SectionName = "Translation";

    // false in the tests, to keep the host quiet. The configuration key stays "BackgroundEnabled"
    // (Translation:BackgroundEnabled / Translation__BackgroundEnabled), only the C# name has the Is prefix.
    [ConfigurationKeyName("BackgroundEnabled")]
    public bool IsBackgroundEnabled { get; set; } = true;

    // The one-time backfill at startup (TranslationBackfillService): listings per batch and the pause between batches.
    public int BackfillBatchSize { get; set; } = 10;
    public int BackfillPauseSeconds { get; set; } = 5;
}

public static class TranslationLanguages
{
    public const string English = "en";

    public static readonly string[] Supported = ["en", "ro"];

    public static string? Normalize(string? lang)
    {
        var code = lang?.Trim().ToLowerInvariant();
        return code is not null && Supported.Contains(code) ? code : null;
    }
}
