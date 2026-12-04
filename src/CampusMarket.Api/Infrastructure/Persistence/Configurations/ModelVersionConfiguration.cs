using System.Text.Json;
using System.Text.Json.Serialization;
using CampusMarket.Api.Domain.ModelVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class ModelVersionConfiguration : IEntityTypeConfiguration<ModelVersion>
{
    public const int MaxModelLength = 32;
    public const int MaxStatusLength = 16;

    // camelCase, and null values left out, so a BuiltIn version is stored as {}.
    private static readonly JsonSerializerOptions SettingsJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public void Configure(EntityTypeBuilder<ModelVersion> builder)
    {
        builder.ToTable("ModelVersions");

        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();

        builder.Property(v => v.Model).HasConversion<string>().HasMaxLength(MaxModelLength).IsRequired();
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(MaxStatusLength).IsRequired();
        builder.Property(v => v.Algorithm).HasMaxLength(ModelVersion.MaxAlgorithmLength).IsRequired();
        builder.Property(v => v.ModelSha256).HasMaxLength(ModelVersion.Sha256Length).IsRequired();
        builder.Property(v => v.DatasetSha256).HasMaxLength(ModelVersion.Sha256Length);
        builder.Property(v => v.GateReasons).HasMaxLength(ModelVersion.MaxGateReasonsLength);
        builder.Property(v => v.Metrics).HasColumnType("jsonb");

        // { "threshold": 0.35 } or { "minConfidence": 0.6 }; {} for the BuiltIn versions (appsettings applies).
        builder.Property(v => v.Settings)
            .HasConversion(s => SerializeSettings(s), json => DeserializeSettings(json))
            .HasColumnType("jsonb")
            .IsRequired();

        // The version number is unique per model.
        builder.HasIndex(v => new { v.Model, v.Version }).IsUnique();

        // At most one active version per model.
        builder.HasIndex(v => v.Model)
            .IsUnique()
            .HasFilter("\"IsActive\"")
            .HasDatabaseName("IX_ModelVersions_Model_Active");

        // The artifact goes with its version (Rejected versions are never deleted anyway).
        builder.HasOne<ModelArtifact>()
            .WithOne()
            .HasForeignKey<ModelArtifact>(a => a.VersionId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static string SerializeSettings(ModelSettings settings) =>
        JsonSerializer.Serialize(new SettingsDocument(settings.Threshold, settings.MinConfidence), SettingsJson);

    private static ModelSettings DeserializeSettings(string json)
    {
        var document = JsonSerializer.Deserialize<SettingsDocument>(json, SettingsJson);
        return document is null ? ModelSettings.None : new ModelSettings(document.Threshold, document.MinConfidence);
    }

    private sealed record SettingsDocument(double? Threshold, double? MinConfidence);
}
