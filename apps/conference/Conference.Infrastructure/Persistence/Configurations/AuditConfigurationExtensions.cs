using Conference.Domain.Common;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Conference.Infrastructure.Persistence.Configurations;

/// <summary>Shared mapping for the audit columns every table carries.</summary>
internal static class AuditConfigurationExtensions
{
    /// <summary>Marks the four audit columns as required. No foreign keys: audit ids may be the system identity (FR-025).</summary>
    public static void ConfigureAudit<T>(this EntityTypeBuilder<T> builder)
        where T : AuditableEntity
    {
        builder.Property(e => e.CreatedBy).IsRequired();
        builder.Property(e => e.CreatedDate).IsRequired();
        builder.Property(e => e.UpdatedBy).IsRequired();
        builder.Property(e => e.UpdatedDate).IsRequired();
    }
}
