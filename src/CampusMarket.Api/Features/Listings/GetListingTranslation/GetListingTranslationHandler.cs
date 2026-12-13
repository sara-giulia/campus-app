using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Common.Translation;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Translations;

namespace CampusMarket.Api.Features.Listings.GetListingTranslation;

// The translation of a listing the caller may see (same rules as GetListingById). A stored translation
// is used while its SourceHash still matches the title and description; otherwise the text is sent to
// the translator, stored and returned. When the translator says the original already is in the target
// language, the original is returned (and that fact is stored, so DeepL is not asked again).
public sealed class GetListingTranslationHandler(
    IListingRepository listings,
    IMemberRepository members,
    IListingTranslationRepository translations,
    ITranslator translator,
    TimeProvider timeProvider)
    : IQueryHandler<GetListingTranslationQuery, GetListingTranslationResponse>
{
    public async Task<Result<GetListingTranslationResponse>> HandleAsync(
        GetListingTranslationQuery query, CancellationToken ct)
    {
        var language = TranslationLanguages.Normalize(query.Lang);
        if (language is null)
            return Result<GetListingTranslationResponse>.Failure(
                Error.Validation("Translation.UnsupportedLanguage", "Language must be en or ro."));

        var listing = await listings.GetByIdAsync(query.Id, ct);

        if (listing is null || !listing.IsVisibleTo(query.RequesterId, query.IsAdmin)
            || (!query.IsAdmin && await members.IsSuspendedAsync(listing.SellerId, timeProvider.GetUtcNow(), ct)))
            return Result<GetListingTranslationResponse>.Failure(
                Error.NotFound("Listing.NotFound", $"Listing '{query.Id}' was not found."));

        if (query.OnlyActive && listing.Status != ListingStatus.Active)
            return Result<GetListingTranslationResponse>.Failure(
                Error.Conflict("Translation.NotActive", "Only an active listing is translated ahead of time."));

        var hash = ListingTranslation.HashOf(listing.Title, listing.Description);
        var stored = await translations.GetAsync(listing.Id, language, ct);
        if (stored is not null && stored.SourceHash == hash)
            return Respond(listing, language, stored);

        TranslatedText translated;
        try
        {
            translated = await translator.TranslateAsync(listing.Title, listing.Description, language, ct);
        }
        catch (TranslationUnavailableException ex)
        {
            // Nothing is stored: the next request tries again.
            return Result<GetListingTranslationResponse>.Failure(ex.IsQuotaExceeded
                ? Error.Unavailable(TranslationErrors.QuotaExceededCode, "The translation quota is used up.")
                : Error.Unavailable(TranslationErrors.UnavailableCode, "The translation is not available right now."));
        }

        var saved = ListingTranslation.Create(
            listing.Id, language, translated.Title, translated.Description,
            translated.SourceLanguage.ToLowerInvariant(), hash, timeProvider.GetUtcNow());
        await translations.SaveAsync(saved, ct);

        return Respond(listing, language, saved);
    }

    private static GetListingTranslationResponse Respond(Listing listing, string language, ListingTranslation translation) =>
        translation.IsOriginal
            ? new(listing.Id, language, listing.Title, listing.Description, translation.SourceLanguage, true)
            : new(listing.Id, language, translation.Title, translation.Description, translation.SourceLanguage, false);
}
