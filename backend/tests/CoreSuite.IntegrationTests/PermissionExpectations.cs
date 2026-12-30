namespace CoreSuite.IntegrationTests;

/// <summary>
/// What each system role holds and what each admin route needs, written out by hand from the permission table of
/// <c>docs/slices/31-roles-and-permissions.md</c> and the design in <c>.ai/current-plan.md</c>. Deliberately independent of
/// <c>RolePermissions</c> and of the attributes on the controllers: a test that read either would agree with its own mistakes.
/// </summary>
internal static class PermissionExpectations
{
    private static readonly string[] Areas = ["candidates", "employees", "contracts", "contract_templates", "hs", "sites", "emails"];

    public static readonly IReadOnlySet<string> Member = new HashSet<string>(Areas.Select(area => $"{area}.read"));

    public static readonly IReadOnlySet<string> Admin = new HashSet<string>(
        Areas.SelectMany(area => new[] { $"{area}.read", $"{area}.manage" })
            .Concat(["sensitive_data.read", "health.read", "pay.read", "members.read", "members.invite", "members.manage"]));

    public static readonly IReadOnlySet<string> Owner = new HashSet<string>(Admin) { "roles.manage", "sensitive_views.read", "company_data.export" };

    public static IReadOnlySet<string> Of(string role) => role switch
    {
        "Member" => Member,
        "Admin" => Admin,
        "Owner" => Owner,
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    /// <summary>
    /// A route that is <c>[AnyMember]</c> because its handler decides (slice 40): what the handler needs for a made-up id, which is the
    /// permissions of every kind of file (an unknown file is 404 only for a caller who may read all of them, 403 for anyone else). The
    /// permission matrix uses this row instead of the empty one above; the per-kind rules are in <c>WithholdingDocumentTests</c>.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> HandlerChecks = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["GET api/admin/documents/{id:guid}/content"] = ["sensitive_data.read", "pay.read", "contract_templates.read", "hs.read"],
    };

    /// <summary>Every admin route except <c>me</c>, with the permissions it needs (all of them). Empty means any member.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Routes = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["GET api/admin/candidates"] = ["candidates.read"],
        ["GET api/admin/candidates/{id:guid}"] = ["candidates.read"],
        ["GET api/admin/candidates/next-to-activate"] = ["candidates.manage", "sensitive_data.read"],
        ["GET api/admin/candidates/ready-ids"] = ["candidates.manage", "sensitive_data.read"],
        ["POST api/admin/candidates/bulk/activate"] = ["candidates.manage", "sensitive_data.read"],
        ["POST api/admin/candidates"] = ["candidates.manage"],
        ["POST api/admin/candidates/{id:guid}/link"] = ["candidates.manage"],
        ["POST api/admin/candidates/{id:guid}/request-changes"] = ["candidates.manage"],
        ["POST api/admin/candidates/{id:guid}/approve"] = ["candidates.manage", "sensitive_data.read", "health.read", "pay.read"],
        ["POST api/admin/candidates/{id:guid}/close"] = ["candidates.manage"],
        ["PUT api/admin/candidates/{id:guid}/invitation"] = ["candidates.manage"],
        ["POST api/admin/candidates/{id:guid}/documents"] = ["candidates.manage"],
        ["GET api/admin/candidates/{id:guid}/hs-acknowledgement"] = ["candidates.read", "sensitive_data.read"],
        ["POST api/admin/candidates/{id:guid}/activate"] = ["candidates.manage", "sensitive_data.read"],
        ["POST api/admin/candidates/{id:guid}/personal-details"] = ["candidates.read", "sensitive_data.read"],
        ["POST api/admin/candidates/{id:guid}/health-details"] = ["candidates.read", "health.read"],
        ["POST api/admin/candidates/{id:guid}/pay-rate"] = ["candidates.read", "pay.read"],
        ["GET api/admin/candidates/{id:guid}/sensitive-views"] = ["candidates.read", "sensitive_views.read"],
        ["GET api/admin/contract-templates"] = ["contract_templates.read"],
        ["GET api/admin/contract-templates/sample"] = ["contract_templates.read"],
        ["GET api/admin/contract-templates/{id:guid}"] = ["contract_templates.read"],
        ["POST api/admin/contract-templates"] = ["contract_templates.manage"],
        ["POST api/admin/contract-templates/{id:guid}/versions"] = ["contract_templates.manage"],
        ["POST api/admin/contract-templates/{id:guid}/active"] = ["contract_templates.manage"],
        ["POST api/admin/contract-templates/preview"] = ["contract_templates.manage"],
        ["GET api/admin/employees/{employeeId:guid}/contracts"] = ["contracts.read"],
        ["POST api/admin/employees/{employeeId:guid}/contracts"] = ["contracts.manage"],
        ["POST api/admin/contracts/{id:guid}/send"] = ["contracts.manage"],
        ["POST api/admin/contracts/{id:guid}/signed"] = ["contracts.manage"],
        ["POST api/admin/contracts/{id:guid}/cancel"] = ["contracts.manage"],
        ["GET api/admin/search"] = [], // any member: the handler answers only the areas held (slice 59)
        ["GET api/admin/dashboard/overview"] = [],
        ["GET api/admin/dashboard/attention-counts"] = [],
        ["GET api/admin/dashboard/activity"] = [],
        ["GET api/admin/dashboard/setup"] = [],
        ["GET api/admin/documents/{id:guid}/content"] = [], // any member: the handler decides by the kind of file (slice 40, AC-31.12)
        ["GET api/admin/data-exports"] = ["company_data.export"],
        ["POST api/admin/data-exports"] = ["company_data.export"],
        ["GET api/admin/email-outbox"] = ["emails.read"],
        ["POST api/admin/email-outbox/{id:guid}/retry"] = ["emails.manage"],
        ["POST api/admin/email-outbox/retry-failed"] = ["emails.manage"],
        ["GET api/admin/email-templates"] = ["emails.read"],
        ["GET api/admin/email-templates/{key}"] = ["emails.read"],
        ["PUT api/admin/email-templates/{key}"] = ["emails.manage"],
        ["POST api/admin/email-templates/{key}/preview"] = ["emails.manage"],
        ["POST api/admin/email-templates/{key}/test-email"] = ["emails.manage"],
        ["POST api/admin/email-templates/{key}/reset"] = ["emails.manage"],
        ["GET api/admin/employees"] = ["employees.read"],
        ["GET api/admin/employees/choices"] = ["employees.read"],
        ["GET api/admin/employees/ids"] = ["employees.read"],
        ["POST api/admin/employees/bulk/site"] = ["employees.manage"],
        ["POST api/admin/employees/bulk/hs-documents"] = ["hs.manage"],
        ["POST api/admin/employees/bulk/hs-links/email"] = ["hs.manage"],
        ["GET api/admin/employees/{id:guid}"] = ["employees.read"],
        ["PUT api/admin/employees/{id:guid}"] = ["employees.manage"],
        ["PUT api/admin/employees/{id:guid}/right-to-work"] = ["employees.manage", "sensitive_data.read"],
        ["POST api/admin/employees/{id:guid}/offboarding"] = ["employees.manage"],
        ["POST api/admin/employees/{id:guid}/offboarding/complete"] = ["employees.manage"],
        ["POST api/admin/employees/{id:guid}/offboarding/cancel"] = ["employees.manage"],
        ["PUT api/admin/employees/{id:guid}/offboarding"] = ["employees.manage"],
        ["POST api/admin/employees/{id:guid}/personal-details"] = ["employees.read", "sensitive_data.read"],
        ["GET api/admin/employees/{id:guid}/sensitive-views"] = ["employees.read", "sensitive_views.read"],
        ["POST api/admin/employees/{id:guid}/documents"] = ["employees.manage"],
        ["POST api/admin/employees/{id:guid}/sites"] = ["employees.manage"],
        ["POST api/admin/employees/{id:guid}/sites/{assignmentId:guid}/end"] = ["employees.manage"],
        ["GET api/admin/employees/import/template"] = ["employees.manage", "sites.manage", "sensitive_data.read", "pay.read"],
        ["POST api/admin/employees/import/preview"] = ["employees.manage", "sites.manage", "sensitive_data.read", "pay.read"],
        ["POST api/admin/employees/import"] = ["employees.manage", "sites.manage", "sensitive_data.read", "pay.read"],
        ["GET api/admin/hs-documents"] = ["hs.read"],
        ["GET api/admin/hs-documents/sample"] = ["hs.read"],
        ["GET api/admin/hs-documents/{id:guid}"] = ["hs.read"],
        ["POST api/admin/hs-documents"] = ["hs.manage"],
        ["POST api/admin/hs-documents/{id:guid}/versions"] = ["hs.manage"],
        ["POST api/admin/hs-documents/{id:guid}/active"] = ["hs.manage"],
        ["POST api/admin/hs-documents/{id:guid}/assignments"] = ["hs.manage"],
        ["GET api/admin/employees/{employeeId:guid}/hs-acknowledgements"] = ["hs.read"],
        ["POST api/admin/employees/{employeeId:guid}/hs-link"] = ["hs.manage"],
        ["POST api/admin/employees/{employeeId:guid}/hs-link/email"] = ["hs.manage"],
        ["GET api/admin/sites"] = ["sites.read"],
        ["GET api/admin/sites/{id:guid}"] = ["sites.read"],
        ["GET api/admin/sites/{id:guid}/assignments"] = ["sites.read", "employees.read"],
        ["POST api/admin/sites"] = ["sites.manage"],
        ["PUT api/admin/sites/{id:guid}"] = ["sites.manage"],
        ["PUT api/admin/sites/{id:guid}/active"] = ["sites.manage"],
        ["GET api/admin/roles"] = ["roles.manage"],
        ["POST api/admin/roles"] = ["roles.manage"],
        ["PUT api/admin/roles/{id:guid}"] = ["roles.manage"],
        ["DELETE api/admin/roles/{id:guid}"] = ["roles.manage"],
        ["GET api/admin/members"] = ["members.read"],
        ["POST api/admin/members/invitations"] = ["members.invite"],
        ["PUT api/admin/members/{userId:guid}/sites"] = ["members.manage"],
        ["POST api/admin/members/invitations/{id:guid}/resend"] = ["members.invite"],
        ["POST api/admin/members/invitations/{id:guid}/revoke"] = ["members.invite"],
        ["PUT api/admin/members/{userId:guid}/role"] = ["members.manage"],
        ["DELETE api/admin/members/{userId:guid}"] = ["members.manage"],
        ["POST api/admin/members/leave"] = [], // any member: leaving needs no permission (AC-33.19)
    };
}
