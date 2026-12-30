using Conference.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="RefreshToken"/> to <c>users.RefreshToken</c> (data-model.md).</summary>
internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    /// <summary>Length of a lowercase hex SHA-256 hash.</summary>
    public const int HashLength = 64;

    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshToken", Schemas.Users);
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.TokenHash).HasMaxLength(HashLength).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.UserId);
        builder.HasIndex(t => t.SessionId);

        builder.Property(t => t.ExpiresAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.UsedAt).HasColumnType("timestamp with time zone");
        builder.Property(t => t.RevokedAt).HasColumnType("timestamp with time zone");

        builder.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);

        // PostgreSQL's xmin system column changes on every update, so two requests that load the same token and both
        // try to use it can't both save: the second gets a concurrency conflict (research R4).
        builder.Property<uint>("xmin").IsRowVersion();

        builder.ConfigureAudit();
    }
}
