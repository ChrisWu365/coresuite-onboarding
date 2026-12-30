using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CoreSuite.Modules.Hr.Encryption;

/// <summary>
/// Encrypts personal information on save and decrypts it when a row is read, so entities and handlers work with
/// plain values while the columns only ever hold ciphertext. This is an interceptor rather than an EF value
/// converter because a converter sees a single value: it cannot know the row id, and without the row id in the
/// associated data a ciphertext could be copied from one candidate to another and still decrypt.
/// Encrypted columns cannot be filtered or sorted in SQL; a field with a <see cref="BlindIndex"/> can be looked up by
/// equality through its fingerprint column. The fingerprint is set here, where the plain value and the key meet.
/// </summary>
internal sealed class FieldEncryptionInterceptor(IFieldProtector protector) : SaveChangesInterceptor, IMaterializationInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Seal(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Seal(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <summary>Runs for every row EF Core turns into an entity, tracked or not, after its mapped values are set.</summary>
    public object InitializedInstance(MaterializationInterceptionData materializationData, object instance)
    {
        // Plain properties are refreshed only here, on materialization: re-querying an already tracked entity does not run it.
        // An entity with encrypted columns must be listed here and in Seal below: without both, its values
        // would be stored plain or not at all.
        if (instance is Candidate candidate)
        {
            Open(materializationData, candidate, CandidateConfiguration.Table, candidate.Id, Candidate.ProtectedFields);
        }
        else if (instance is Employee employee)
        {
            Open(materializationData, employee, EmployeeConfiguration.Table, employee.Id, Employee.ProtectedFields);
        }
        else if (instance is AuditLog log)
        {
            Open(materializationData, log, AuditLogConfiguration.Table, log.Id, AuditLog.ProtectedFields);
        }

        return instance;
    }

    private void Seal(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<Candidate>())
        {
            Seal(entry, CandidateConfiguration.Table, entry.Entity.Id, Candidate.ProtectedFields);
        }

        foreach (var entry in context.ChangeTracker.Entries<Employee>())
        {
            Seal(entry, EmployeeConfiguration.Table, entry.Entity.Id, Employee.ProtectedFields);
        }

        foreach (var entry in context.ChangeTracker.Entries<AuditLog>())
        {
            Seal(entry, AuditLogConfiguration.Table, entry.Entity.Id, AuditLog.ProtectedFields);
        }
    }

    private void Seal<TEntity>(EntityEntry<TEntity> entry, string table, Guid rowId, IReadOnlyList<ProtectedField<TEntity>> fields)
        where TEntity : class
    {
        if (entry.State is EntityState.Deleted or EntityState.Detached)
        {
            return;
        }

        foreach (var field in fields)
        {
            var context = field.Context(table, rowId);
            var stored = entry.Property<string?>(field.ShadowProperty);
            var plaintext = field.Read(entry.Entity);
            var storedPlaintext = stored.CurrentValue is null ? null : protector.Unprotect(stored.CurrentValue, context);

            // Only a changed value gets a new ciphertext: encryption is randomized, so re-encrypting an unchanged
            // value would make every save rewrite every encrypted column.
            if (!string.Equals(plaintext, storedPlaintext, StringComparison.Ordinal))
            {
                stored.CurrentValue = plaintext is null ? null : protector.Protect(plaintext, context);
            }

            if (field.Index is { } index)
            {
                // Also filled when missing (rows from before the index existed): the startup backfill relies on it.
                var fingerprint = entry.Property<string?>(index.Column);
                if (plaintext is null)
                {
                    fingerprint.CurrentValue = null;
                }
                else
                {
                    var wanted = protector.Fingerprint(index.Normalize(plaintext), index.Purpose);
                    if (!string.Equals(fingerprint.CurrentValue, wanted, StringComparison.Ordinal))
                    {
                        fingerprint.CurrentValue = wanted;
                    }
                }
            }
        }
    }

    private void Open<TEntity>(
        MaterializationInterceptionData row, TEntity entity, string table, Guid rowId, IReadOnlyList<ProtectedField<TEntity>> fields)
    {
        foreach (var field in fields)
        {
            var ciphertext = row.GetPropertyValue<string?>(field.ShadowProperty);
            field.Write(entity, ciphertext is null ? null : protector.Unprotect(ciphertext, field.Context(table, rowId)));
        }
    }
}
