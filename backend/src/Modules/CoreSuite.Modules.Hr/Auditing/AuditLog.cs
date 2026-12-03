using CoreSuite.Modules.Hr.Candidates;

namespace CoreSuite.Modules.Hr.Auditing;

/// <summary>
/// One append-only line of history for a business entity: who did what, when, and which status change it
/// caused. Rows are only ever inserted, in the same <c>SaveChanges</c> as the change they describe.
/// </summary>
public sealed class AuditLog
{
    public const string CandidateEntity = "Candidate";

    /// <summary>Actor recorded for the anonymous public endpoints, where there is no signed-in user.</summary>
    public const string CandidateActor = "candidate";

    public AuditLog(
        string entityType, Guid entityId, string action, string? fromStatus, string? toStatus, string? reason, string actor, DateTimeOffset occurredAt)
    {
        Id = Guid.CreateVersion7();
        EntityType = entityType;
        EntityId = entityId;
        Action = action;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        Reason = reason;
        Actor = actor;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }

    public string EntityType { get; private set; }

    public Guid EntityId { get; private set; }

    public string Action { get; private set; }

    public string? FromStatus { get; private set; }

    public string? ToStatus { get; private set; }

    public string? Reason { get; private set; }

    public string Actor { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }
}

/// <summary>Action names written to <c>audit_logs.action</c> for candidates.</summary>
public static class CandidateAuditActions
{
    public const string Created = "Created";

    public const string LinkRegenerated = "LinkRegenerated";

    public const string Submitted = "Submitted";

    public const string ReviewStarted = "ReviewStarted";

    public const string ChangesRequested = "ChangesRequested";

    public const string Approved = "Approved";

    public const string Rejected = "Rejected";

    public const string DocumentUploaded = "DocumentUploaded";

    public const string DocumentReplaced = "DocumentReplaced";

    public const string ConvertedToEmployee = "ConvertedToEmployee";
}

internal static class AuditLogExtensions
{
    /// <summary>
    /// Queues the audit row of a status change (or of the creation, where <paramref name="fromStatus"/> is null);
    /// the caller's next <c>SaveChanges</c> writes it together with the change itself.
    /// </summary>
    public static void AddCandidateTransition(
        this HrDbContext db, Candidate candidate, string action, CandidateStatus? fromStatus, string actor, DateTimeOffset now, string? reason = null) =>
        db.AuditLogs.Add(new AuditLog(
            AuditLog.CandidateEntity, candidate.Id, action, fromStatus?.ToString(), candidate.Status.ToString(), reason, actor, now));

    /// <summary>
    /// Queues the audit row of an action that leaves the status as it is; no statuses are recorded.
    /// <paramref name="detail"/> says what the action applied to (for a document, its type code; for a conversion,
    /// the id of the employee it created) and is stored in
    /// the <c>reason</c> column, the one free-text column of the log, so the history can show it.
    /// </summary>
    public static void AddCandidateAction(
        this HrDbContext db, Candidate candidate, string action, string actor, DateTimeOffset now, string? detail = null) =>
        db.AuditLogs.Add(new AuditLog(AuditLog.CandidateEntity, candidate.Id, action, null, null, detail, actor, now));
}
