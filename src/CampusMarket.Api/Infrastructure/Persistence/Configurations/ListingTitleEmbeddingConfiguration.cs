using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class ListingTitleEmbeddingConfiguration : IEntityTypeConfiguration<ListingTitleEmbedding>
{
    public void Configure(EntityTypeBuilder<ListingTitleEmbedding> builder)
    {
        builder.ToTable("ListingTitleEmbeddings");

        builder.HasKey(e => e.ListingId);
        builder.Property(e => e.ListingId).ValueGeneratedNever();

        builder.Property(e => e.Embedding).HasColumnType($"vector({ImageEmbedding.Dimensions})").IsRequired();
        builder.Property(e => e.Model).HasMaxLength(100).IsRequired();
        builder.Property(e => e.TextHash).HasMaxLength(64).IsRequired();

        // HNSW index for cosine distance (<=>), the one the title search orders by.
        builder.HasIndex(e => e.Embedding)
            .HasMethod("hnsw")
            .HasOperators("vector_cosine_ops");

        // One row per listing; cascades with the listing so a deleted listing cannot be a result.
        builder.HasOne<Listing>()
            .WithOne()
            .HasForeignKey<ListingTitleEmbedding>(e => e.ListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
