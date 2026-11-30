using CampusMarket.Api.Domain.AuditLog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

// No relationship to Members/Listings/...: an entry must survive the deletion of its actor or target.
public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public const int MaxActionLength = 64;
    public const int MaxActorRoleLength = 16;
    public const int MaxTargetTypeLength = 32;

    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.OccurredAt).IsRequired();
        builder.Property(e => e.ActorId);
        builder.Property(e => e.ActorRole)
            .HasConversion<string>()
            .HasMaxLength(MaxActorRoleLength)
            .IsRequired();
        builder.Property(e => e.Action)
            .HasConversion<string>()
            .HasMaxLength(MaxActionLength)
            .IsRequired();
        builder.Property(e => e.TargetType)
            .HasConversion<string>()
            .HasMaxLength(MaxTargetTypeLength)
            .IsRequired();
        builder.Property(e => e.TargetId)
            .HasMaxLength(AuditEntry.MaxTargetIdLength)
            .IsRequired();
        builder.Property(e => e.Details)
            .HasMaxLength(AuditEntry.MaxDetailsLength);

        // The default listing (newest first), then the three filters the admin page uses.
        builder.HasIndex(e => e.OccurredAt).IsDescending();
        builder.HasIndex(e => new { e.ActorId, e.OccurredAt });
        builder.HasIndex(e => new { e.TargetType, e.TargetId, e.OccurredAt });
        builder.HasIndex(e => new { e.Action, e.OccurredAt });
    }
}
