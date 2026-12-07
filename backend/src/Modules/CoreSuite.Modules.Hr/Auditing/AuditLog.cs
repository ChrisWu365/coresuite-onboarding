using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Employees;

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

    /// <summary>The candidate asked for a new link after theirs expired; no address or link is recorded.</summary>
    public const string LinkResent = "LinkResent";

    public const string Submitted = "Submitted";

    /// <summary>A wizard step was saved by the candidate; the detail is the step name, never a value.</summary>
    public const string StepSaved = "StepSaved";

    public const string ReviewStarted = "ReviewStarted";

    public const string ChangesRequested = "ChangesRequested";

    public const string Approved = "Approved";

    public const string Rejected = "Rejected";

    public const string DocumentUploaded = "DocumentUploaded";

    public const string DocumentReplaced = "DocumentReplaced";

    public const string ConvertedToEmployee = "ConvertedToEmployee";
}

/// <summary>Action names written to <c>audit_logs.action</c> for employees.</summary>
public static class EmployeeAuditActions
{
    /// <summary>The profile was replaced. Records that it happened, never what the values were: no personal data in the log.</summary>
    public const string ProfileUpdated = "ProfileUpdated";

    /// <summary>A document was uploaded; the detail is its type code.</summary>
    public const string DocumentUploaded = "DocumentUploaded";

    /// <summary>The employee was assigned to a site; the detail is the site name.</summary>
    public const string SiteAssigned = "SiteAssigned";

    /// <summary>An assignment was ended; the detail is the site name.</summary>
    public const string SiteAssignmentEnded = "SiteAssignmentEnded";

    /// <summary>An H&amp;S document version was assigned; the detail is the document id and version, no personal data.</summary>
    public const string HsAssigned = "HsAssigned";

    /// <summary>The admin issued a new H&amp;S link for copying; the old link stopped working. No link or address is recorded.</summary>
    public const string HsLinkRegenerated = "HsLinkRegenerated";

    /// <summary>The admin queued an H&amp;S link email; the detail is the job id.</summary>
    public const string HsLinkEmailQueued = "HsLinkEmailQueued";

    /// <summary>The admin put a failed H&amp;S link email back in the queue; the detail is the job id.</summary>
    public const string HsLinkEmailRetried = "HsLinkEmailRetried";

    /// <summary>A copied H&amp;S link cancelled a waiting or failed link email; the detail is the job id.</summary>
    public const string HsLinkEmailCancelled = "HsLinkEmailCancelled";

    /// <summary>The employee became <c>Active</c>; with an override the detail holds the reason and the unmet items.</summary>
    public const string Activated = "EmployeeActivated";

    /// <summary>Offboarding started; the detail is the offboarding date (ISO), never the notes.</summary>
    public const string OffboardingStarted = "OffboardingStarted";

    /// <summary>Offboarding completed: the employee is <c>Inactive</c> and their assignments ended.</summary>
    public const string OffboardingCompleted = "OffboardingCompleted";

    /// <summary>The employee acknowledged an H&amp;S document version through their link; the detail is the document id and version.</summary>
    public const string HsAcknowledged = "HsAcknowledged";
}

/// <summary>Action names written to <c>audit_logs.action</c> for contracts; each records the status change.</summary>
public static class ContractAuditActions
{
    public const string Created = "ContractCreated";

    public const string Sent = "ContractSent";

    public const string ContractSigned = "ContractSigned";

    public const string Cancelled = "ContractCancelled";

    public const string Expired = "ContractExpired";
}

/// <summary>Action names written to <c>audit_logs.action</c> for H&amp;S documents.</summary>
public static class HsDocumentAuditActions
{
    /// <summary>Version 1 uploaded or a new version published; the detail is the version number.</summary>
    public const string Published = "HsDocumentPublished";

    public const string Deactivated = "HsDocumentDeactivated";

    public const string Reactivated = "HsDocumentReactivated";
}

/// <summary>Action names written to <c>audit_logs.action</c> for email templates; the wording itself is not recorded.</summary>
public static class EmailTemplateAuditActions
{
    public const string Updated = "EmailTemplateUpdated";

    public const string Reset = "EmailTemplateReset";
}

/// <summary>Action names written to <c>audit_logs.action</c> for contract templates.</summary>
public static class ContractTemplateAuditActions
{
    public const string Created = "ContractTemplateCreated";

    /// <summary>A new version was published; the detail is the version number.</summary>
    public const string VersionPublished = "ContractTemplateVersionPublished";

    public const string Deactivated = "ContractTemplateDeactivated";

    public const string Reactivated = "ContractTemplateReactivated";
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

    /// <summary>
    /// Queues the audit row of an action on an employee; no statuses are recorded. <paramref name="detail"/> is
    /// stored in the <c>reason</c> column, the one free-text column of the log, and must hold no personal data.
    /// </summary>
    public static void AddEmployeeAction(
        this HrDbContext db, Employee employee, string action, string actor, DateTimeOffset now, string? detail = null) =>
        db.AddEmployeeAction(employee.Id, action, actor, now, detail);

    /// <summary>
    /// Queues the audit row of an employee's lifecycle change; <paramref name="employee"/> already holds the new status.
    /// <paramref name="reason"/> goes to the free-text <c>reason</c> column and holds no personal data.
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
