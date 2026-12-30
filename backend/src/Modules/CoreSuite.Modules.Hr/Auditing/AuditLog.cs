using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Encryption;

namespace CoreSuite.Modules.Hr.Auditing;

/// <summary>
/// One append-only line of history for a business entity: who did what, when, and which status change it
/// caused. Rows are only ever inserted, in the same transaction as the change they describe: usually its
/// <c>SaveChanges</c>, for H&amp;S assignments a set-based insert (<c>HsAssignments</c>).
/// </summary>
public sealed class AuditLog
{
    public const string CandidateEntity = "Candidate";

    public const string EmployeeEntity = "Employee";

    public const string ContractEntity = "Contract";

    public const string HsDocumentEntity = "HsDocument";

    public const string EmailTemplateEntity = "EmailTemplate";

    public const string ContractTemplateEntity = "ContractTemplate";

    /// <summary>Actor recorded for the anonymous public endpoints, where there is no signed-in user.</summary>
    public const string CandidateActor = "candidate";

    /// <summary>Actor recorded when an employee acts through their emailed H&amp;S link.</summary>
    public const string EmployeeLinkActor = "employee-link";

    /// <summary>
    /// The one encrypted column (slice 63): a text that says something about a person (<see cref="AuditReasons"/>), bound to its row
    /// and written and read by <see cref="FieldEncryptionInterceptor"/>.
    /// </summary>
    internal static readonly IReadOnlyList<ProtectedField<AuditLog>> ProtectedFields =
        [new("reason_encrypted", Required: false, log => log.PersonalReason, (log, value) => log.PersonalReason = value)];

    // Used by EF Core when it materializes a row.
    private AuditLog()
    {
        EntityType = Action = Actor = string.Empty;
    }

    public AuditLog(
        string entityType, Guid entityId, string action, string? fromStatus, string? toStatus, string? reason, string actor, DateTimeOffset occurredAt)
    {
        Id = Guid.CreateVersion7();
        EntityType = entityType;
        EntityId = entityId;
        Action = action;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        if (AuditReasons.IsPersonal(action))
        {
            PersonalReason = reason;
        }
        else
        {
            FixedReason = reason;
        }

        Actor = actor;
        OccurredAt = occurredAt;
    }

    public Guid Id { get; private set; }

    public string EntityType { get; private set; }

    public Guid EntityId { get; private set; }

    public string Action { get; private set; }

    public string? FromStatus { get; private set; }

    public string? ToStatus { get; private set; }

    /// <summary>The detail or reason of the entry: of the two columns, the one that is set.</summary>
    public string? Reason => PersonalReason ?? FixedReason;

    /// <summary>A fixed text (ids, names of steps and sites, dates), stored readable in <c>reason</c>.</summary>
    internal string? FixedReason { get; private set; }

    /// <summary>A text about a person, stored encrypted in <c>reason_encrypted</c>.</summary>
    internal string? PersonalReason { get; private set; }

    public string Actor { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }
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

    /// <summary>Queues the audit row of one step of a transaction that moves a candidate through more than one status.</summary>
    public static void AddCandidateStep(
        this HrDbContext db, Candidate candidate, string action, CandidateStatus fromStatus, CandidateStatus toStatus, string actor, DateTimeOffset now) =>
        db.AuditLogs.Add(new AuditLog(
            AuditLog.CandidateEntity, candidate.Id, action, fromStatus.ToString(), toStatus.ToString(), null, actor, now));

    /// <summary>
    /// Queues the audit row of an action that leaves the status as it is; no statuses are recorded.
    /// <paramref name="detail"/> says what the action applied to (for a document, its type code; for a conversion,
    /// the id of the employee it created) and is stored as
    /// the entry's reason, so the history can show it.
    /// </summary>
    public static void AddCandidateAction(
        this HrDbContext db, Candidate candidate, string action, string actor, DateTimeOffset now, string? detail = null) =>
        db.AddCandidateAction(candidate.Id, action, actor, now, detail);

    /// <summary>The same by id, for a caller that has not loaded the candidate (an outbox job knows only the id).</summary>
    public static void AddCandidateAction(
        this HrDbContext db, Guid candidateId, string action, string actor, DateTimeOffset now, string? detail = null) =>
        db.AuditLogs.Add(new AuditLog(AuditLog.CandidateEntity, candidateId, action, null, null, detail, actor, now));

    /// <summary>
    /// Queues the audit row of an action on an employee; no statuses are recorded. <paramref name="detail"/> is
    /// stored as the entry's reason. It is stored readable unless <see cref="AuditReasons"/> says the action is personal.
    /// </summary>
    public static void AddEmployeeAction(
        this HrDbContext db, Employee employee, string action, string actor, DateTimeOffset now, string? detail = null) =>
        db.AddEmployeeAction(employee.Id, action, actor, now, detail);

    /// <summary>
    /// Queues the audit row of an employee's lifecycle change; <paramref name="employee"/> already holds the new status.
    /// <paramref name="reason"/> is stored encrypted when <see cref="AuditReasons"/> says the action is personal.
    /// </summary>
    public static void AddEmployeeTransition(
        this HrDbContext db, Employee employee, string action, LifecycleStatus fromStatus, string actor, DateTimeOffset now, string? reason = null) =>
        db.AuditLogs.Add(new AuditLog(
            AuditLog.EmployeeEntity, employee.Id, action, fromStatus.ToString(), employee.LifecycleStatus.ToString(), reason, actor, now));

    /// <summary>By id, for callers that never load the employee (for example the end of assignments by a site deactivation).</summary>
    public static void AddEmployeeAction(
        this HrDbContext db, Guid employeeId, string action, string actor, DateTimeOffset now, string? detail = null) =>
        db.AuditLogs.Add(new AuditLog(AuditLog.EmployeeEntity, employeeId, action, null, null, detail, actor, now));

    /// <summary>Queues the audit row of a contract's status change (creation: <paramref name="fromStatus"/> is null).</summary>
    public static void AddContractTransition(
        this HrDbContext db, Contract contract, string action, ContractStatus? fromStatus, string actor, DateTimeOffset now) =>
        db.AuditLogs.Add(new AuditLog(
            AuditLog.ContractEntity, contract.Id, action, fromStatus?.ToString(), contract.Status.ToString(), null, actor, now));

    /// <summary>Queues the audit row of an action on an H&amp;S document; <paramref name="detail"/> holds no personal data.</summary>
    public static void AddHsDocumentAction(
        this HrDbContext db, Guid hsDocumentId, string action, string actor, DateTimeOffset now, string? detail = null) =>
        db.AuditLogs.Add(new AuditLog(AuditLog.HsDocumentEntity, hsDocumentId, action, null, null, detail, actor, now));

    /// <summary>Queues the audit row of an action on a contract template; <paramref name="detail"/> holds no personal data.</summary>
    public static void AddContractTemplateAction(
        this HrDbContext db, Guid contractTemplateId, string action, string actor, DateTimeOffset now, string? detail = null) =>
        db.AuditLogs.Add(new AuditLog(AuditLog.ContractTemplateEntity, contractTemplateId, action, null, null, detail, actor, now));

    /// <summary>Queues the audit row of an edit or reset of an email template; the detail is the template key.</summary>
    public static void AddEmailTemplateAction(
        this HrDbContext db, EmailTemplate template, string action, string actor, DateTimeOffset now) =>
        db.AuditLogs.Add(new AuditLog(AuditLog.EmailTemplateEntity, template.Id, action, null, null, template.Key.ToString(), actor, now));
}
