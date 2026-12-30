namespace CoreSuite.Modules.Hr.Auditing;

/// <summary>
/// Which history texts say something about a person and are stored encrypted (slice 63). Every action is in one of the two
/// lists, retired ones included (their rows are still there); a test fails for a new action until it is sorted. An action
/// that is in neither counts as personal.
/// </summary>
internal static class AuditReasons
{
    public static readonly IReadOnlySet<string> Personal = new HashSet<string>(StringComparer.Ordinal)
    {
        // Typed by HR. "Rejected" is what a closing was called before slice 46.
        CandidateAuditActions.ChangesRequested,
        CandidateAuditActions.Closed,
        "Rejected",
        // Empty today; before slice 17 the typed reason of an override.
        EmployeeAuditActions.Activated,
        // The pay amounts before and after.
        CandidateAuditActions.Approved,
    };

    /// <summary>Ids, version numbers, dates, names of steps, fields and sites, constant sentences, or nothing at all.</summary>
    public static readonly IReadOnlySet<string> Fixed = new HashSet<string>(StringComparer.Ordinal)
    {
        CandidateAuditActions.Created, CandidateAuditActions.LinkRegenerated, CandidateAuditActions.LinkResent,
        CandidateAuditActions.Submitted, CandidateAuditActions.StepSaved, CandidateAuditActions.ReviewRequested,
        CandidateAuditActions.AgreementGenerated, CandidateAuditActions.InvitationCorrected, CandidateAuditActions.DocumentUploaded,
        CandidateAuditActions.DocumentReplaced, CandidateAuditActions.Activated, CandidateAuditActions.AgreementSigned,
        CandidateAuditActions.HsQuizPassed, CandidateAuditActions.HsReadConfirmed, CandidateAuditActions.InductionSigned,
        CandidateAuditActions.EmailRetried, "ConvertedToEmployee", "ReviewStarted",
        EmployeeAuditActions.RightToWorkUpdated, EmployeeAuditActions.ProfileUpdated, EmployeeAuditActions.SiteAssigned,
        EmployeeAuditActions.SiteAssignmentEnded, EmployeeAuditActions.HsAssigned, EmployeeAuditActions.HsLinkRegenerated,
        EmployeeAuditActions.HsLinkEmailQueued, EmployeeAuditActions.HsLinkEmailRetried, EmployeeAuditActions.HsLinkEmailCancelled,
        EmployeeAuditActions.Imported, EmployeeAuditActions.OffboardingStarted, EmployeeAuditActions.OffboardingCancelled,
        EmployeeAuditActions.OffboardingDateChanged, EmployeeAuditActions.OffboardingCompleted, EmployeeAuditActions.HsAcknowledged,
        ContractAuditActions.Created, ContractAuditActions.Sent, ContractAuditActions.ContractSigned, ContractAuditActions.Cancelled,
        ContractAuditActions.Expired, ContractAuditActions.AssignedToEmployee,
        HsDocumentAuditActions.Published, HsDocumentAuditActions.Deactivated, HsDocumentAuditActions.Reactivated,
        EmailTemplateAuditActions.Updated, EmailTemplateAuditActions.Reset,
        ContractTemplateAuditActions.Created, ContractTemplateAuditActions.VersionPublished, ContractTemplateAuditActions.Deactivated,
        ContractTemplateAuditActions.Reactivated,
    };

    public static bool IsPersonal(string action) => !Fixed.Contains(action);
}
