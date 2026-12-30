using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Auditing;

/// <summary>Audit rows written with one statement, for changes that cover many records.</summary>
internal static class AuditLogBulkInsert
{
    public static async Task InsertAuditLogsAsync(this HrDbContext db, IReadOnlyCollection<AuditLog> audits, CancellationToken ct)
    {
        if (audits.Count == 0)
        {
            return;
        }

        // This insert goes around EF and so around the interceptor that encrypts: it takes fixed texts only.
        if (audits.FirstOrDefault(audit => audit.PersonalReason is not null) is { } personal)
        {
            throw new InvalidOperationException($"A personal history text ({personal.Action}) cannot be inserted in bulk: it would be stored unencrypted.");
        }

        var ids = audits.Select(audit => audit.Id).ToArray();
        var types = audits.Select(audit => audit.EntityType).ToArray();
        var entities = audits.Select(audit => audit.EntityId).ToArray();
        var actions = audits.Select(audit => audit.Action).ToArray();
        var from = audits.Select(audit => audit.FromStatus).ToArray();
        var to = audits.Select(audit => audit.ToStatus).ToArray();
        var reasons = audits.Select(audit => audit.FixedReason).ToArray();
        var actors = audits.Select(audit => audit.Actor).ToArray();
        var times = audits.Select(audit => audit.OccurredAt).ToArray();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.audit_logs (id, tenant_id, entity_type, entity_id, action, from_status, to_status, reason, actor, occurred_at)
            SELECT row.id, {db.RequiredTenantId()}, row.type, row.entity_id, row.action, row.from_status, row.to_status, row.reason, row.actor, row.at
            FROM unnest({ids}, {types}, {entities}, {actions}, {from}, {to}, {reasons}, {actors}, {times})
                AS row(id, type, entity_id, action, from_status, to_status, reason, actor, at)
            """, ct);
    }
}
