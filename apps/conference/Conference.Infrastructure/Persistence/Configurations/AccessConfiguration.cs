using Conference.Domain.References;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Domain;
using Shared.Infrastructure;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="Access"/> to <c>reference.Access</c> and seeds it (FR-001).</summary>
internal sealed class AccessConfiguration : IEntityTypeConfiguration<Access>
{
    public void Configure(EntityTypeBuilder<Access> builder)
    {
        builder.ToTable("Access", Schemas.Reference);
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Description).HasMaxLength(Access.MaxDescriptionLength).IsRequired();
        builder.HasIndex(a => a.Description).IsUnique();
        builder.ConfigureAudit();

        // Anonymous objects, because the entity's setters are private. Description is the name people read, so it may
        // differ from the enum name the API sends ("Co-Host" vs CoHost, feature 015 research R1).
        builder.HasData(
            Seed(AccessId.Admin, "Admin"),
            Seed(AccessId.Host, "Host"),
            Seed(AccessId.Guest, "Guest"),
            Seed(AccessId.CoHost, "Co-Host"),
            Seed(AccessId.Speaker, "Speaker"));
    }

    private static object Seed(AccessId id, string description) => new
    {
        Id = id,
        Description = description,
        CreatedBy = SystemIdentity.Id,
        CreatedDate = SeedData.SeedDate,
        UpdatedBy = SystemIdentity.Id,
        UpdatedDate = SeedData.SeedDate,
    };
}
