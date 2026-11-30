using System.Security.Cryptography;
using System.Text;

namespace CampusMarket.Api.Domain.Translations;

// The title and description of a listing in one language (table ListingTranslations, unique per
// listing and language). SourceHash is the hash of the original title and description: when the seller
// edits them it no longer matches and the translation is stale (made again on the next request).
public sealed class ListingTranslation
{
    public Guid ListingId { get; private set; }
    public string TargetLanguage { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string SourceLanguage { get; private set; } = string.Empty;
    public string SourceHash { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    private ListingTranslation() { }

    public static ListingTranslation Create(
        Guid listingId, string targetLanguage, string title, string? description,
        string sourceLanguage, string sourceHash, DateTimeOffset now) => new()
    {
        ListingId = listingId,
        TargetLanguage = targetLanguage,
        Title = title,
        Description = description,
        SourceLanguage = sourceLanguage,
        SourceHash = sourceHash,
        CreatedAt = now
    };

    // True when the original was already in the target language: the row holds the original text.
    public bool IsOriginal => string.Equals(SourceLanguage, TargetLanguage, StringComparison.OrdinalIgnoreCase);

    // SHA-256 of the title and the description (hex).
    public static string HashOf(string title, string? description) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{title}\n{description}")));
}
