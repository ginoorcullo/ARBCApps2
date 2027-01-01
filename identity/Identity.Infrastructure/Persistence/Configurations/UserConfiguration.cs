using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="User"/> to <c>identity.User</c>.</summary>
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("User", Schemas.Identity, table =>
            table.HasCheckConstraint("CK_User_FailedSignInCount", "\"FailedSignInCount\" >= 0"));
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.Property(u => u.FirstName).HasMaxLength(User.MaxNameLength).IsRequired();
        builder.Property(u => u.LastName).HasMaxLength(User.MaxNameLength).IsRequired();

        // The case-insensitive collation makes the unique indexes treat "Ana" and "ana" as equal.
        builder.Property(u => u.Email).HasMaxLength(User.MaxEmailLength).IsRequired().UseCollation(Collations.CaseInsensitive);
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.Username).HasMaxLength(User.MaxNameLength).IsRequired().UseCollation(Collations.CaseInsensitive);
        builder.HasIndex(u => u.Username).IsUnique();

        builder.Property(u => u.IsActive).IsRequired();
        builder.Property(u => u.FailedSignInCount).IsRequired();
        builder.Property(u => u.LockoutEndsAt).HasColumnType("timestamp with time zone");

        builder.HasOne(u => u.Details).WithOne().HasForeignKey<UserDetails>(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(u => u.Roles).WithOne().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.ConfigureAudit();
    }
}
