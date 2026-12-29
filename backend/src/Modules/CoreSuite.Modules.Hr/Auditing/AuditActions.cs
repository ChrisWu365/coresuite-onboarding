namespace CoreSuite.Modules.Hr.Auditing;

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

    /// <summary>The candidate's details went to HR for review before the agreement.</summary>
    public const string ReviewRequested = "ReviewRequested";

    /// <summary>The agreement was generated right after the candidate's submission, with no review.</summary>
    public const string AgreementGenerated = "AgreementGenerated";

    public const string ChangesRequested = "ChangesRequested";

    public const string Approved = "Approved";

    /// <summary>HR closed the candidate, with a reason. Rows written before slice 46 say <c>Rejected</c>.</summary>
    public const string Closed = "Closed";

    /// <summary>HR corrected the invitation; the detail is the names of the changed fields, never their values.</summary>
    public const string InvitationCorrected = "InvitationCorrected";

    public const string DocumentUploaded = "DocumentUploaded";

    public const string DocumentReplaced = "DocumentReplaced";

    /// <summary>HR activated the worker (<c>ReadyForActivation</c> to <c>Active</c>); the detail is the id of the employee created.</summary>
    public const string Activated = "Activated";

    /// <summary>The candidate signed the agreement electronically (<c>ContractReady</c> to <c>ContractSigned</c>).</summary>
    public const string AgreementSigned = "AgreementSigned";

    /// <summary>The candidate passed the quiz of a locked H&amp;S version (the detail is the document id and version).</summary>
    public const string HsQuizPassed = "HsQuizPassed";

    /// <summary>The candidate confirmed reading a locked H&amp;S version that has no quiz (the detail is the document id and version).</summary>
    public const string HsReadConfirmed = "HsReadConfirmed";

    /// <summary>The candidate signed the H&amp;S declaration (<c>ContractSigned</c> to <c>ReadyForActivation</c>).</summary>
    public const string InductionSigned = "InductionSigned";

    /// <summary>An administrator put the candidate's failed email back in the queue (the detail is the job id).</summary>
    public const string EmailRetried = "EmailRetried";
}

/// <summary>Action names written to <c>audit_logs.action</c> for employees.</summary>
public static class EmployeeAuditActions
{
    /// <summary>HR changed the right to work; the detail names the changed fields, never their values.</summary>
    public const string RightToWorkUpdated = "RightToWorkUpdated";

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

    /// <summary>The employee was created <c>Active</c> by the activation of its candidate.</summary>
    public const string Activated = "EmployeeActivated";

    /// <summary>The employee was created <c>Active</c> by the spreadsheet import; the reason is the fixed override reason.</summary>
    public const string Imported = "EmployeeImported";

    /// <summary>Offboarding started; the detail is the offboarding date (ISO), never the notes.</summary>
    public const string OffboardingStarted = "OffboardingStarted";

    /// <summary>A started offboarding was cancelled; the detail is the date that was planned.</summary>
    public const string OffboardingCancelled = "OffboardingCancelled";

    /// <summary>The last day of a running offboarding was changed; the detail is the old and the new date.</summary>
    public const string OffboardingDateChanged = "OffboardingDateChanged";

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

    /// <summary>A candidate's agreement moved to the employee the candidate became; the status is unchanged.</summary>
    public const string AssignedToEmployee = "ContractAssignedToEmployee";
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
