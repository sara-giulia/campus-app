using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.SavedSearches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class SavedSearchMatchConfiguration : IEntityTypeConfiguration<SavedSearchMatch>
{
    public void Configure(EntityTypeBuilder<SavedSearchMatch> builder)
    {
        builder.ToTable("SavedSearchMatches");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        // A listing is matched (and announced) at most once per search.
        builder.HasIndex(m => new { m.SavedSearchId, m.ListingId }).IsUnique();

        // When the search or the listing is deleted, the matches go too.
        builder.HasOne<SavedSearch>()
            .WithMany()
            .HasForeignKey(m => m.SavedSearchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Listing>()
            .WithMany()
            .HasForeignKey(m => m.ListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
