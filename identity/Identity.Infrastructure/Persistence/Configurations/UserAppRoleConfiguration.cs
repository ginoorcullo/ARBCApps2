using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Infrastructure;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="UserAppRole"/> to <c>identity.UserAppRole</c>.</summary>
internal sealed class UserAppRoleConfiguration : IEntityTypeConfiguration<UserAppRole>
{
    public void Configure(EntityTypeBuilder<UserAppRole> builder)
    {
        builder.ToTable("UserAppRole", Schemas.Identity);

        // This key is what allows only one role per app.
        builder.HasKey(r => new { r.UserId, r.AppCode });
        builder.Property(r => r.AppCode).HasMaxLength(App.MaxCodeLength).ValueGeneratedNever();

        // An update carries the role it replaces, so when two hub admins change the same person's role at the same moment,
        // the second one is told, instead of silently overwriting the first.
        builder.Property(r => r.RoleName).HasMaxLength(AppRole.MaxNameLength).IsRequired().IsConcurrencyToken();

        // Two columns, so the database itself refuses a role that belongs to another app.
        builder.HasOne<AppRole>()
            .WithMany()
            .HasForeignKey(r => new { r.AppCode, r.RoleName })
            .OnDelete(DeleteBehavior.Restrict);

        builder.ConfigureAudit();
    }
}
