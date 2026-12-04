using CampusMarket.Api.Domain.Listings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class ListingConfiguration : IEntityTypeConfiguration<Listing>
{
    public void Configure(EntityTypeBuilder<Listing> builder)
    {
        builder.ToTable("Listings");

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();

        builder.Property(l => l.Title).IsRequired().HasMaxLength(Listing.MaxTitleLength);
        builder.Property(l => l.Description).HasMaxLength(Listing.MaxDescriptionLength);
        
        // Category, Condition and Price are null only on a draft that was saved without them (a draft needs
        // just a title; Listing.Publish refuses it until all three are set).
        builder.Property(l => l.Category).HasConversion<string>().IsRequired(false);
        builder.Property(l => l.Condition).HasConversion<string>().IsRequired(false);
        builder.Property(l => l.Status).HasConversion<string>();

        // EF Core never passes null to a value converter, so the lambdas only see a real price.
        builder.Property(l => l.Price)
            .HasConversion(money => money!.Amount, amount => Money.Create(amount).Value)
            .IsRequired(false);

        // No foreign key on purpose: deactivating or deleting a pickup point does not touch
        // old listings that still reference it. The frontend resolves the name/coords via GetPickupPoints.
        builder.Property(l => l.PickupPointId);
        builder.HasIndex(l => l.PickupPointId);

        // The seller-chosen handoff location. Mapped as an owned entity on three nullable columns
        // on the Listings table; the three are null together when the seller picked a pickup point
        // or nothing at all. Listing.Create and UpdateDetails enforce the XOR with PickupPointId.
        builder.OwnsOne(l => l.CustomPickup, cp =>
        {
            cp.Property(p => p.Latitude).HasColumnName("CustomPickupLatitude");
            cp.Property(p => p.Longitude).HasColumnName("CustomPickupLongitude");
            cp.Property(p => p.Label).HasColumnName("CustomPickupLabel").HasMaxLength(CustomPickup.MaxLabelLength);
        });

        // Null when the listing has never been promoted or when the promotion has already ended.
        // Indexed because the search uses it in the OrderBy that puts promoted listings first.
        builder.Property(l => l.PromotedUntil);
        builder.HasIndex(l => l.PromotedUntil);

        builder.Property(l => l.Version).IsConcurrencyToken();

        builder.HasMany(l => l.Reservations)
            .WithOne()
            .HasForeignKey(r => r.ListingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(l => l.Reservations)
            .HasField("_reservations")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
