using CampusMarket.Api.Domain.Translations;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.Api.Infrastructure.Persistence;

public sealed class EfListingTranslationRepository(CampusMarketDbContext db) : IListingTranslationRepository
{
    public Task<ListingTranslation?> GetAsync(Guid listingId, string targetLanguage, CancellationToken ct = default) =>
        db.ListingTranslations.AsNoTracking()
            .FirstOrDefaultAsync(t => t.ListingId == listingId && t.TargetLanguage == targetLanguage, ct);

    public async Task<IReadOnlyList<ListingTranslation>> GetManyAsync(
        IReadOnlyCollection<Guid> listingIds, string targetLanguage, CancellationToken ct = default) =>
        await db.ListingTranslations.AsNoTracking()
            .Where(t => t.TargetLanguage == targetLanguage && listingIds.Contains(t.ListingId))
            .ToListAsync(ct);

    // INSERT ... ON CONFLICT DO UPDATE on the unique key: a translation made twice at the same moment
    // (a request and the background service) cannot fail.
    public async Task SaveAsync(ListingTranslation t, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "ListingTranslations" ("ListingId", "TargetLanguage", "Title", "Description", "SourceLanguage", "SourceHash", "CreatedAt")
             VALUES ({t.ListingId}, {t.TargetLanguage}, {t.Title}, {t.Description}, {t.SourceLanguage}, {t.SourceHash}, {t.CreatedAt})
             ON CONFLICT ("ListingId", "TargetLanguage") DO UPDATE SET
                 "Title" = EXCLUDED."Title", "Description" = EXCLUDED."Description",
                 "SourceLanguage" = EXCLUDED."SourceLanguage", "SourceHash" = EXCLUDED."SourceHash",
                 "CreatedAt" = EXCLUDED."CreatedAt"
             """, ct);
}
