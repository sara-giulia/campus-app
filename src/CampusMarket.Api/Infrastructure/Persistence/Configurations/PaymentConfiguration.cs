using CampusMarket.Api.Domain.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.ListingId).IsRequired();
        builder.Property(p => p.MemberId).IsRequired();

        builder.Property(p => p.SessionId)
            .IsRequired()
            .HasMaxLength(Payment.MaxSessionIdLength);
        // The webhook looks payments up by this id, so the index also guarantees uniqueness.
        builder.HasIndex(p => p.SessionId).IsUnique();

        builder.Property(p => p.Currency)
            .IsRequired()
            .HasMaxLength(Payment.MaxCurrencyLength);

        builder.Property(p => p.AmountMinor).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().IsRequired();
        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.CompletedAt);

        builder.HasIndex(p => p.CreatedAt);
    }
}
