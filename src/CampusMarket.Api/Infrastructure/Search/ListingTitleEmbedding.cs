using Pgvector;

namespace CampusMarket.Api.Infrastructure.Search;

// The CLIP text vector of one listing's title (table ListingTitleEmbeddings, column vector(512) of pgvector).
// Not part of the domain: only the title lane of the search by photo uses it. One row per listing; the row
// goes away with its listing (cascade). TextHash: so the indexer knows the title changed and the row must be
// remade; Model: so a change of the CLIP revision triggers a reindex of every row.
public sealed class ListingTitleEmbedding
{
    public Guid ListingId { get; private set; }
    public Vector Embedding { get; private set; } = null!;
    public string Model { get; private set; } = string.Empty;
    public string TextHash { get; private set; } = string.Empty;
    public DateTimeOffset IndexedAt { get; private set; }

    private ListingTitleEmbedding() { }

    public static ListingTitleEmbedding Create(Guid listingId, float[] embedding, string model, string textHash, DateTimeOffset now) =>
        new()
        {
            ListingId = listingId,
            Embedding = new Vector(embedding),
            Model = model,
            TextHash = textHash,
            IndexedAt = now
        };

    public void Replace(float[] embedding, string model, string textHash, DateTimeOffset now)
    {
        Embedding = new Vector(embedding);
        Model = model;
        TextHash = textHash;
        IndexedAt = now;
    }

    // The same hash shape as ListingEmbedding: lower-cased title; the title of the listing is what the CLIP text
    // encoder sees, nothing else. Diacritics are kept (CLIP's BPE tokenises byte-by-byte for non-ASCII).
    public static string HashOf(string title)
    {
        var folded = title.Trim().ToLowerInvariant();
        var bytes = System.Text.Encoding.UTF8.GetBytes(folded);
        var hash = System.Security.Cryptography.SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }
}
