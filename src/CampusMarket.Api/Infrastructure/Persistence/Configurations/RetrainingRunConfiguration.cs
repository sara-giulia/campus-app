using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class RetrainingRunConfiguration : IEntityTypeConfiguration<RetrainingRun>
{
    public const int MaxStatusLength = 16;
    public const int MaxStageLength = 32;

    // Created by hand in the AddModelVersions migration: an index on a constant, so at most ONE row is
    // Queued or Running (a unique index on Status with this filter would allow one Queued AND one Running).
    public const string OpenRunIndexName = RetrainingRun.OneOpenIndexName;

    public void Configure(EntityTypeBuilder<RetrainingRun> builder)
    {
        builder.ToTable("RetrainingRuns");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(MaxStatusLength).IsRequired();
        builder.Property(r => r.Stage).HasConversion<string>().HasMaxLength(MaxStageLength);
        builder.Property(r => r.Error).HasMaxLength(RetrainingRun.MaxErrorLength);
        builder.Property(r => r.ExampleCounts).HasColumnType("jsonb");

        // Newest-first listing of the runs.
        builder.HasIndex(r => r.RequestedAt).IsDescending();
    }
}
