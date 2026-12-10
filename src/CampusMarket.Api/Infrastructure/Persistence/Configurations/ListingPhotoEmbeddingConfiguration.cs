using CampusMarket.Api.Common.Search;
using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;
using CampusMarket.Api.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class ListingPhotoEmbeddingConfiguration : IEntityTypeConfiguration<ListingPhotoEmbedding>
{
    public void Configure(EntityTypeBuilder<ListingPhotoEmbedding> builder)
    {
        builder.ToTable("ListingPhotoEmbeddings");

        builder.HasKey(e => e.PhotoId);
        builder.Property(e => e.PhotoId).ValueGeneratedNever();
        builder.Property(e => e.ListingId).IsRequired();

        builder.Property(e => e.Embedding).HasColumnType($"vector({ImageEmbedding.Dimensions})").IsRequired();
        builder.Property(e => e.Model).HasMaxLength(100).IsRequired();

        // HNSW index for the cosine distance (<=>), the one SearchByPhoto orders by.
        builder.HasIndex(e => e.Embedding)
            .HasMethod("hnsw")
            .HasOperators("vector_cosine_ops");

        // One row per photo. The row goes away with its photo; and with the listing (through the photo).
        builder.HasOne<Photo>()
            .WithOne()
            .HasForeignKey<ListingPhotoEmbedding>(e => e.PhotoId)
            .OnDelete(DeleteBehavior.Cascade);

        // Group-by-listing in the search is the hot path; and the backfill filters by listing status
        // through the listing id.
        builder.HasIndex(e => e.ListingId);
        builder.HasOne<Listing>()
            .WithMany()
            .HasForeignKey(e => e.ListingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
