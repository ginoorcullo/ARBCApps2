using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="RefreshToken"/> to <c>identity.RefreshToken</c>.</summary>
internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    /// <summary>Length of a lowercase hex SHA-256 hash.</summary>
    public const int HashLength = 64;

    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshToken", Schemas.Identity);
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.TokenHash).HasMaxLength(HashLength).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.UserId);
        builder.HasIndex(t => t.SessionId);
        // Every sign-in deletes the expired tokens, so finding them must stay fast.
        builder.HasIndex(t => t.ExpiresAt);

        builder.Property(t => t.ExpiresAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.UsedAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.RevokedAt).HasColumnType("timestamp with time zone");

        builder.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);

        // PostgreSQL's xmin system column changes on every update, so two requests that load the same token and both
        // try to use it can't both save: the second gets a concurrency conflict.
        builder.Property<uint>("xmin").IsRowVersion();

        builder.ConfigureAudit();
    }
}
