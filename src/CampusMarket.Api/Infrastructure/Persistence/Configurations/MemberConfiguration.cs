using CampusMarket.Api.Domain.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarket.Api.Infrastructure.Persistence.Configurations;

public sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.ToTable("Members");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Name).IsRequired().HasMaxLength(100);

        builder.Property(m => m.Email)
            .HasConversion(email => email.Value, value => Email.Create(value).Value);
        
        builder.HasIndex(m => m.Email).IsUnique();

        builder.Property(m => m.PasswordHash);

        builder.Property(m => m.Role)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(MemberRole.Student);

        // NULL for a member without a profile picture.
        builder.Property(m => m.AvatarId);

        // Suspension (all NULL for a member who was never suspended).
        builder.Property(m => m.SuspendedAt);
        builder.Property(m => m.SuspendedUntil);
        builder.Property(m => m.SuspensionReason).HasMaxLength(Member.MaxSuspensionReasonLength);
        builder.Property(m => m.SuspendedById);

        // Opt-in email-code 2FA; Admin is always on regardless of this flag (Member.IsTwoFactorRequired).
        // The columns keep their original names (no migration): only the C# properties have the Is prefix.
        builder.Property(m => m.IsTwoFactorEnabled).HasColumnName("TwoFactorEnabled").HasDefaultValue(false);

        // Opt-in weekly digest email; DigestPeriodStart is NULL while it is off.
        builder.Property(m => m.IsWeeklyDigestEnabled).HasColumnName("WeeklyDigestEnabled").HasDefaultValue(false);
        builder.Property(m => m.DigestPeriodStart);

        // Login lockout (Member.RecordFailedLogin); 0 / NULL for a member without recent failures.
        builder.Property(m => m.FailedLoginCount).HasDefaultValue(0);
        builder.Property(m => m.FirstFailedLoginAt);
        builder.Property(m => m.LockedUntil);
    }
}
