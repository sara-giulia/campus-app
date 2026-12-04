using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

// Separate from ModelVersions, so reading the version history never loads the model bytes.
// The one-to-one relationship (FK, cascade) is configured in ModelVersionConfiguration.
public sealed class ModelArtifactConfiguration : IEntityTypeConfiguration<ModelArtifact>
{
    public void Configure(EntityTypeBuilder<ModelArtifact> builder)
    {
        builder.ToTable("ModelArtifacts");

        builder.HasKey(a => a.VersionId);
        builder.Property(a => a.VersionId).ValueGeneratedNever();
        builder.Property(a => a.Content).HasColumnType("bytea").IsRequired();
    }
}
