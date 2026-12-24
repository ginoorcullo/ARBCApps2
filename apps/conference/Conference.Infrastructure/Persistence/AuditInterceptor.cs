using Conference.Application.Abstractions;
using Conference.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Conference.Infrastructure.Persistence;

/// <summary>
/// Fills the audit columns on every save, so no caller can forget them (FR-022).
/// Inserts get all four values; updates get only the updated pair, and created values can never change.
/// </summary>
/// <param name="currentUser">Who is saving.</param>
/// <param name="timeProvider">The clock; replaceable in tests.</param>
public sealed class AuditInterceptor(ICurrentUser currentUser, TimeProvider timeProvider) : SaveChangesInterceptor
{
    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyAudit(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyAudit(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyAudit(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        Guid userId = currentUser.UserId;

        // Entries<T>() runs DetectChanges first, so entities added through navigations are included.
        foreach (EntityEntry<AuditableEntity> entry in context.ChangeTracker.Entries<AuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    // EF can write the private setters through the property entry.
                    entry.Property(nameof(AuditableEntity.CreatedBy)).CurrentValue = userId;
                    entry.Property(nameof(AuditableEntity.CreatedDate)).CurrentValue = now;
                    entry.Property(nameof(AuditableEntity.UpdatedBy)).CurrentValue = userId;
                    entry.Property(nameof(AuditableEntity.UpdatedDate)).CurrentValue = now;
                    break;

                case EntityState.Modified:
                    entry.Property(nameof(AuditableEntity.UpdatedBy)).CurrentValue = userId;
                    entry.Property(nameof(AuditableEntity.UpdatedDate)).CurrentValue = now;
                    entry.Property(nameof(AuditableEntity.CreatedBy)).IsModified = false;
                    entry.Property(nameof(AuditableEntity.CreatedDate)).IsModified = false;
                    break;
            }
        }
    }
}
