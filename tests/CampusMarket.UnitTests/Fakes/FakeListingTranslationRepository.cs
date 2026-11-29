using CampusMarket.Api.Domain.Translations;

namespace CampusMarket.UnitTests.Fakes;

public sealed class FakeListingTranslationRepository : IListingTranslationRepository
{
    public List<ListingTranslation> Items { get; } = new();

    public Task<ListingTranslation?> GetAsync(Guid listingId, string targetLanguage, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(t => t.ListingId == listingId && t.TargetLanguage == targetLanguage));

    public Task<IReadOnlyList<ListingTranslation>> GetManyAsync(IReadOnlyCollection<Guid> listingIds, string targetLanguage, CancellationToken ct = default)
    {
        IReadOnlyList<ListingTranslation> found = Items.Where(t => t.TargetLanguage == targetLanguage && listingIds.Contains(t.ListingId)).ToList();
        return Task.FromResult(found);
    }

    public Task SaveAsync(ListingTranslation translation, CancellationToken ct = default)
    {
        Items.RemoveAll(t => t.ListingId == translation.ListingId && t.TargetLanguage == translation.TargetLanguage);
        Items.Add(translation);
        return Task.CompletedTask;
    }
}
