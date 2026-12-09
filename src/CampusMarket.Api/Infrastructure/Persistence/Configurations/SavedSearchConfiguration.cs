using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.SavedSearches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class SavedSearchConfiguration : IEntityTypeConfiguration<SavedSearch>
{
    public void Configure(EntityTypeBuilder<SavedSearch> builder)
    {
        builder.ToTable("SavedSearches");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Keyword).HasMaxLength(SavedSearch.MaxKeywordLength);
        builder.Property(s => s.Category).HasConversion<string>();
        builder.Property(s => s.Condition).HasConversion<string>();

        builder.HasIndex(s => s.MemberId);

        // The searches of a deleted member go with them.
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(s => s.MemberId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
