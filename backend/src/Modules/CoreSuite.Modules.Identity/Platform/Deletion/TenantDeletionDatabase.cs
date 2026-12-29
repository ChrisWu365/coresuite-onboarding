using CoreSuite.SharedKernel.Database;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>What the start-up grants the application role for the deletion of companies (slice 60).</summary>
internal static class TenantDeletionDatabase
{
    public static readonly string[] Functions = ["tenant_deletion_due(text)", "delete_due_tenant(text)", "guard_tenant_deletion()"];

    /// <summary>
    /// No <c>INSERT</c> of <c>status</c> (an inserted <c>Completed</c> row would be a false proof no trigger sees) or of the time of the
    /// request, no <c>UPDATE</c> of <c>held_at</c> or of what the request says, and no <c>DELETE</c>.
    /// </summary>
    public static readonly TableRights Rights = new(
        "tenant_deletions",
        "SELECT, INSERT (id, tenant_id, reason, requested_by), "
        + "UPDATE (reminded_at, status, cancelled_at, cancelled_by, rows_deleted_at, row_counts, file_count, completed_at)");
}
