using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Translations;

namespace CampusMarket.Api.Features.Listings;

// The cached English titles for the cards of a list (GetListings, GetSimilarListings). Only the fresh ones
// (the listing was not edited since); never calls the translator, so a listing without a translation
// keeps its original title.
public static class TranslatedTitles
{
    public static async Task<Dictionary<Guid, string>> EnglishAsync(
        IListingTranslationRepository translations, string? lang, IReadOnlyList<Listing> page, CancellationToken ct)
    {
        if (TranslationLanguages.Normalize(lang) != TranslationLanguages.English || page.Count == 0)
            return [];

        var stored = await translations.GetManyAsync(page.Select(l => l.Id).ToList(), TranslationLanguages.English, ct);
        var byId = page.ToDictionary(l => l.Id);
        return stored
            .Where(t => !t.IsOriginal && t.SourceHash == ListingTranslation.HashOf(byId[t.ListingId].Title, byId[t.ListingId].Description))
            .ToDictionary(t => t.ListingId, t => t.Title);
    }
}
