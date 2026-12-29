using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>
/// The request to delete a company and, afterwards, the proof that it was deleted: ids, a reason and numbers, nothing that names a
/// person. <see cref="Status"/> changes only through the methods below; the database checks the same moves with a trigger, because
/// the proof must hold against the application itself (AC-60.17).
/// </summary>
public sealed class TenantDeletion
{
    /// <summary>The waiting period. The database function <c>identity.tenant_deletion_due</c> holds the same 90 days (2160 hours).</summary>
    public const int WaitingDays = 90;

    private StateMachine<TenantDeletionStatus, TenantDeletionTrigger>? _machine;

    // Used by EF Core when it materializes a row.
    private TenantDeletion()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>No foreign key: the proof outlives the company.</summary>
    public string TenantId { get; private set; } = string.Empty;

    public TenantDeletionReason Reason { get; private set; }

    public Guid RequestedBy { get; private set; }

    /// <summary>Set by the database: the application may not write it, or the database's own check would repeat what it says.</summary>
    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>Set only by the start-up after a restore: a held request is never deleted by itself, it can only be cancelled.</summary>
    public DateTimeOffset? HeldAt { get; private set; }

    public DateTimeOffset? RemindedAt { get; private set; }

    public TenantDeletionStatus Status { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public Guid? CancelledBy { get; private set; }

    public DateTimeOffset? RowsDeletedAt { get; private set; }

    /// <summary>Deleted rows per table (<c>schema.table</c>).</summary>
    public IReadOnlyDictionary<string, long>? RowCounts { get; private set; }

    public int? FileCount { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset DueAt => RequestedAt.AddDays(WaitingDays);

    /// <summary>The day to show: none while the request is on hold.</summary>
    public DateTimeOffset? ShownDueAt => HeldAt is null ? DueAt : null;

    private StateMachine<TenantDeletionStatus, TenantDeletionTrigger> Machine => _machine ??= BuildMachine();

    public static TenantDeletion Schedule(string tenantId, TenantDeletionReason reason, Guid requestedBy) =>
        new() { Id = Guid.CreateVersion7(), TenantId = tenantId, Reason = reason, RequestedBy = requestedBy };

    /// <summary>After a restore: the request of a line of the list, with its old id and time.</summary>
    public static TenantDeletion FromProof(DeletionProof proof) => new()
    {
        Id = proof.Id,
        TenantId = proof.TenantId,
        Reason = proof.Reason,
        RequestedBy = proof.RequestedBy,
        RequestedAt = proof.RequestedAt,
    };

    /// <summary>The proof of this deletion, as the list and the administrator get it. Only once the rows are gone.</summary>
    public DeletionProof ToProof() => new(
        Id, TenantId, Reason, RequestedAt, RequestedBy, RowsDeletedAt.GetValueOrDefault(),
        RowCounts ?? new Dictionary<string, long>(), FileCount.GetValueOrDefault());

    /// <summary>After a restore: this request may have been cancelled after the backup, so it never runs by itself (AC-60.22).</summary>
    public void Hold(DateTimeOffset now)
    {
        if (Status != TenantDeletionStatus.Scheduled)
        {
            throw new DomainException("Only a waiting deletion can be put on hold.");
        }

        HeldAt ??= now;
    }

    /// <summary>After a restore: the list proves that this request ran, so it runs again.</summary>
    public void Release() => HeldAt = null;

    public void Cancel(Guid cancelledBy, DateTimeOffset now)
    {
        Machine.Fire(TenantDeletionTrigger.Cancel);
        CancelledBy = cancelledBy;
        CancelledAt = now;
    }

    public void DeleteRows(IReadOnlyDictionary<string, long> rowCounts, int fileCount, DateTimeOffset now)
    {
        if (HeldAt is not null)
        {
            throw new DomainException("A deletion on hold can only be cancelled.");
        }

        Machine.Fire(TenantDeletionTrigger.DeleteRows);
        RowCounts = rowCounts;
        FileCount = fileCount;
        RowsDeletedAt = now;
    }

    public void Complete(DateTimeOffset now)
    {
        Machine.Fire(TenantDeletionTrigger.Complete);
        CompletedAt = now;
    }

    private StateMachine<TenantDeletionStatus, TenantDeletionTrigger> BuildMachine()
    {
        var machine = new StateMachine<TenantDeletionStatus, TenantDeletionTrigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((status, trigger) => throw new DomainException(new Error(
            ErrorKind.Conflict, "deletion_transition_refused", $"'{trigger}' is not allowed while the deletion is {status}.")));

        machine.Configure(TenantDeletionStatus.Scheduled)
            .Permit(TenantDeletionTrigger.Cancel, TenantDeletionStatus.Cancelled)
            .Permit(TenantDeletionTrigger.DeleteRows, TenantDeletionStatus.DeletingFiles);
        machine.Configure(TenantDeletionStatus.DeletingFiles)
            .Permit(TenantDeletionTrigger.Complete, TenantDeletionStatus.Completed);
        return machine;
    }
}

internal enum TenantDeletionTrigger
{
    Cancel,
    DeleteRows,
    Complete,
}
