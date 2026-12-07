using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Domain.Push;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("PushSubscriptions");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Endpoint).HasMaxLength(PushSubscription.MaxEndpointLength);
        builder.Property(s => s.P256dh).HasMaxLength(PushSubscription.MaxKeyLength);
        builder.Property(s => s.Auth).HasMaxLength(PushSubscription.MaxKeyLength);

        builder.HasIndex(s => s.Endpoint).IsUnique();
        builder.HasIndex(s => s.MemberId);

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(s => s.MemberId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
