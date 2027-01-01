using Identity.Domain.Apps;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Domain;
using Shared.Infrastructure;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="AppRole"/> to <c>identity.AppRole</c> and seeds it.</summary>
internal sealed class AppRoleConfiguration : IEntityTypeConfiguration<AppRole>
{
    public void Configure(EntityTypeBuilder<AppRole> builder)
    {
        builder.ToTable("AppRole", Schemas.Identity);
        builder.HasKey(r => new { r.AppCode, r.Name });
        builder.Property(r => r.AppCode).HasMaxLength(App.MaxCodeLength);
        builder.Property(r => r.Name).HasMaxLength(AppRole.MaxNameLength).ValueGeneratedNever();
        builder.Property(r => r.DisplayName).HasMaxLength(AppRole.MaxDisplayNameLength).IsRequired();
        builder.ConfigureAudit();

        // Anonymous objects, because the entity's setters are private.
        builder.HasData(SeedData.Apps.SelectMany(app => app.Roles).Select(role => new
        {
            role.AppCode,
            role.Name,
            role.DisplayName,
            CreatedBy = SystemIdentity.Id,
            CreatedDate = SeedData.SeedDate,
            UpdatedBy = SystemIdentity.Id,
            UpdatedDate = SeedData.SeedDate,
        }));
    }
}
