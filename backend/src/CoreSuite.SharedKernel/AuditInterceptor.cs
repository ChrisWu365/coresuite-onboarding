using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Stamps the audit columns of every <see cref="AuditableEntity"/> on save, so no handler can forget them or
/// forge them. Outside a request (startup, background work) there is no caller and the "by" columns stay null.
/// </summary>
public sealed class AuditInterceptor(ICurrentUser currentUser) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Stamp(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var userId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = userId;
            }
            else if (entry.State == EntityState.Modified)
            {
                // The creation stamp is write-once: an update must never rewrite who created the row or when.
                var createdAt = entry.Property(entity => entity.CreatedAt);
                var createdBy = entry.Property(entity => entity.CreatedBy);
                createdAt.CurrentValue = createdAt.OriginalValue;
                createdBy.CurrentValue = createdBy.OriginalValue;
                createdAt.IsModified = false;
                createdBy.IsModified = false;
            }
            else
            {
                continue;
            }

            entry.Entity.UpdatedAt = now;
            entry.Entity.UpdatedBy = userId;
        }
    }
}
