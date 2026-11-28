using CampusMarket.Api.Domain.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class TwoFactorChallengeConfiguration : IEntityTypeConfiguration<TwoFactorChallenge>
{
    public void Configure(EntityTypeBuilder<TwoFactorChallenge> builder)
    {
        builder.ToTable("TwoFactorChallenges");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        // SHA-256 as hex: always 64 characters.
        builder.Property(c => c.CodeHash).IsRequired().HasMaxLength(64);

        builder.Property(c => c.MemberId).IsRequired();
        builder.HasIndex(c => c.MemberId);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.ExpiresAt).IsRequired();
        builder.Property(c => c.LastSentAt).IsRequired();
        builder.Property(c => c.ConsumedAt);
        builder.Property(c => c.Attempts).IsRequired();
    }
}
