using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="PasswordResetCode"/> to <c>identity.PasswordResetCode</c>.</summary>
internal sealed class PasswordResetCodeConfiguration : IEntityTypeConfiguration<PasswordResetCode>
{
    public void Configure(EntityTypeBuilder<PasswordResetCode> builder)
    {
        builder.ToTable("PasswordResetCode", Schemas.Identity);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.CodeHash).HasMaxLength(RefreshTokenConfiguration.HashLength).IsRequired();
        builder.HasIndex(c => c.CodeHash).IsUnique();

        // Serves the "at most 3 codes per hour" count, which filters by user and creation time.
        builder.HasIndex(c => new { c.UserId, c.CreatedDate });

        builder.Property(c => c.ExpiresAt).HasColumnType("timestamp with time zone");
        builder.Property(c => c.UsedAt).HasColumnType("timestamp with time zone");
        builder.Property(c => c.CancelledAt).HasColumnType("timestamp with time zone");
        builder.Property(c => c.RequestedByAdmin).IsRequired();

        builder.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.ConfigureAudit();
    }
}
