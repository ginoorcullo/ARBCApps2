using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shared.Domain;

namespace Shared.Infrastructure;

/// <summary>Shared mapping for the audit columns every table carries.</summary>
public static class AuditConfigurationExtensions
{
    /// <summary>
    /// Marks the four audit columns as required. No foreign keys: audit ids may be the system identity, which has no
    /// user row.
    /// </summary>
    /// <typeparam name="T">The entity type.</typeparam>
    /// <param name="builder">The entity's mapping.</param>
    public static void ConfigureAudit<T>(this EntityTypeBuilder<T> builder)
        where T : AuditableEntity
    {
        builder.Property(e => e.CreatedBy).IsRequired();
        builder.Property(e => e.CreatedDate).IsRequired();
        builder.Property(e => e.UpdatedBy).IsRequired();
        builder.Property(e => e.UpdatedDate).IsRequired();
    }
}
