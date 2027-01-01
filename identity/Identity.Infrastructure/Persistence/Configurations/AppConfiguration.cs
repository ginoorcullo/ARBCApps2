using Identity.Domain.Apps;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Domain;
using Shared.Infrastructure;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="App"/> to <c>identity.App</c> and seeds it.</summary>
internal sealed class AppConfiguration : IEntityTypeConfiguration<App>
{
    public void Configure(EntityTypeBuilder<App> builder)
    {
        builder.ToTable("App", Schemas.Identity);
        builder.HasKey(a => a.Code);
        builder.Property(a => a.Code).HasMaxLength(App.MaxCodeLength).ValueGeneratedNever();
        builder.Property(a => a.Name).HasMaxLength(App.MaxNameLength).IsRequired();

        // An update carries the version it started from, so the second of two changes at the same moment finds no row and
        // gets a concurrency conflict.
        builder.Property(a => a.Version).IsConcurrencyToken();

        builder.HasMany(a => a.Roles).WithOne().HasForeignKey(r => r.AppCode).OnDelete(DeleteBehavior.Restrict);

        builder.ConfigureAudit();

        // Anonymous objects, because the entity's setters are private.
        builder.HasData(SeedData.Apps.Select(app => new
        {
            app.Code,
            app.Name,
            app.Version,
            CreatedBy = SystemIdentity.Id,
            CreatedDate = SeedData.SeedDate,
            UpdatedBy = SystemIdentity.Id,
            UpdatedDate = SeedData.SeedDate,
        }));
    }
}
