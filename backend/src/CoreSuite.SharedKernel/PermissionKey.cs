using System.Text.Json.Serialization;

namespace CoreSuite.SharedKernel;

/// <summary>
/// What a member may do in a tenant (slice 31). Serialized by its wire name (<c>candidates.read</c>); the wire name is also
/// what the client compares against. A <c>Manage</c> permission includes the <c>Read</c> of its area; in a custom role some
/// permissions include or need others too (<c>PermissionRules</c> in the Identity module). The permissions of the system roles
/// are mapped in that module: add a value here and, if a system role should hold it, there; the <c>Owner</c> role holds every
/// value by itself.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PermissionKey>))]
public enum PermissionKey
{
    [JsonStringEnumMemberName("candidates.read")]
    CandidatesRead,

    [JsonStringEnumMemberName("candidates.manage")]
    CandidatesManage,

    [JsonStringEnumMemberName("employees.read")]
    EmployeesRead,

    [JsonStringEnumMemberName("employees.manage")]
    EmployeesManage,

    [JsonStringEnumMemberName("contracts.read")]
    ContractsRead,

    [JsonStringEnumMemberName("contracts.manage")]
    ContractsManage,

    [JsonStringEnumMemberName("contract_templates.read")]
    ContractTemplatesRead,

    [JsonStringEnumMemberName("contract_templates.manage")]
    ContractTemplatesManage,

    [JsonStringEnumMemberName("hs.read")]
    HsRead,

    [JsonStringEnumMemberName("hs.manage")]
    HsManage,

    [JsonStringEnumMemberName("sites.read")]
    SitesRead,

    [JsonStringEnumMemberName("sites.manage")]
    SitesManage,

    [JsonStringEnumMemberName("emails.read")]
    EmailsRead,

    [JsonStringEnumMemberName("emails.manage")]
    EmailsManage,

    [JsonStringEnumMemberName("sensitive_data.read")]
    SensitiveDataRead,

    [JsonStringEnumMemberName("health.read")]
    HealthRead,

    [JsonStringEnumMemberName("pay.read")]
    PayRead,

    [JsonStringEnumMemberName("members.read")]
    MembersRead,

    [JsonStringEnumMemberName("members.invite")]
    MembersInvite,

    [JsonStringEnumMemberName("members.manage")]
    MembersManage,

    [JsonStringEnumMemberName("roles.manage")]
    RolesManage,

    [JsonStringEnumMemberName("sensitive_views.read")]
    SensitiveViewsRead,

    [JsonStringEnumMemberName("company_data.export")]
    CompanyDataExport,
}
