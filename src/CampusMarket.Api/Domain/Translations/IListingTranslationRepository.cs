namespace CampusMarket.Api.Domain.Translations;

public interface IListingTranslationRepository
{
    Task<ListingTranslation?> GetAsync(Guid listingId, string targetLanguage, CancellationToken ct = default);

    // The stored translations of these listings, for the lists. Staleness is checked by the caller.
    Task<IReadOnlyList<ListingTranslation>> GetManyAsync(IReadOnlyCollection<Guid> listingIds, string targetLanguage, CancellationToken ct = default);

    // Inserts or replaces the row of (ListingId, TargetLanguage); two requests at once cannot clash.
    Task SaveAsync(ListingTranslation translation, CancellationToken ct = default);
}
