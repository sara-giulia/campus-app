using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Translations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class ListingTranslationConfiguration : IEntityTypeConfiguration<ListingTranslation>
{
    public void Configure(EntityTypeBuilder<ListingTranslation> builder)
    {
        builder.ToTable("ListingTranslations");

        // One row per listing and language (the unique key).
        builder.HasKey(t => new { t.ListingId, t.TargetLanguage });

        builder.Property(t => t.TargetLanguage).HasMaxLength(10).IsRequired();
        builder.Property(t => t.Title).HasMaxLength(500).IsRequired();
        builder.Property(t => t.SourceLanguage).HasMaxLength(10).IsRequired();
        builder.Property(t => t.SourceHash).HasMaxLength(64).IsRequired();
        builder.Ignore(t => t.IsOriginal);

        // The translations go with the listing.
        builder.HasOne<Listing>()
            .WithMany()
            .HasForeignKey(t => t.ListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
