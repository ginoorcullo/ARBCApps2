using Conference.Domain.References;
using Conference.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="User"/> to <c>users.User</c>.</summary>
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("User", Schemas.Users, table =>
            table.HasCheckConstraint("CK_User_FailedSignInCount", "\"FailedSignInCount\" >= 0"));
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.Property(u => u.FirstName).HasMaxLength(User.MaxNameLength).IsRequired();
        builder.Property(u => u.LastName).HasMaxLength(User.MaxNameLength).IsRequired();

        // The case-insensitive collation makes the unique indexes treat "Ana" and "ana" as equal (FR-007).
        builder.Property(u => u.Email).HasMaxLength(User.MaxEmailLength).IsRequired().UseCollation(Collations.CaseInsensitive);
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.Username).HasMaxLength(User.MaxNameLength).IsRequired().UseCollation(Collations.CaseInsensitive);
        builder.HasIndex(u => u.Username).IsUnique();

        // Lockout (FR-011). The default fills existing rows when the migration adds the column.
        builder.Property(u => u.FailedSignInCount).IsRequired().HasDefaultValue(0);
        builder.Property(u => u.LockoutEndsAt).HasColumnType("timestamp with time zone");

        builder.HasOne<Access>().WithMany().HasForeignKey(u => u.AccessId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(u => u.Details).WithOne().HasForeignKey<UserDetails>(d => d.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.ConfigureAudit();
    }
}
