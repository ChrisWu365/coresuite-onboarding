using System.Net.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// One request for every admin route that takes a record id, built from the ids of a tenant (AC-29.16). The table is checked
/// against the routes the application really has, so a new route without an entry fails <c>TenantIsolationReadTests</c>.
/// </summary>
internal static class TenantRoutes
{
    public static readonly IReadOnlyDictionary<string, Func<HttpClient, TenantData, Task<HttpResponseMessage>>> Requests =
        new Dictionary<string, Func<HttpClient, TenantData, Task<HttpResponseMessage>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["GET api/admin/candidates/{id:guid}"] = (c, t) => c.GetAsync($"/api/admin/candidates/{t.CandidateId}"),
            ["POST api/admin/candidates/{id:guid}/link"] = (c, t) => c.PostAsJsonAsync($"/api/admin/candidates/{t.CandidateId}/link", new { sendEmail = false }),
            ["POST api/admin/candidates/{id:guid}/request-changes"] = (c, t) => ReviewTestKit.PostReviewAsync(c, t.CandidateId, ReviewTestKit.RequestChanges, ReviewTestKit.BodyFor(ReviewTestKit.RequestChanges)),
            ["POST api/admin/candidates/{id:guid}/approve"] = (c, t) => ReviewTestKit.PostReviewAsync(c, t.CandidateId, ReviewTestKit.Approve, null),
            ["POST api/admin/candidates/{id:guid}/close"] = (c, t) => ReviewTestKit.PostReviewAsync(c, t.CandidateId, ReviewTestKit.Close, ReviewTestKit.BodyFor(ReviewTestKit.Close)),
            ["PUT api/admin/candidates/{id:guid}/invitation"] = (c, t) => CorrectionKit.CorrectAsync(c, t.CandidateId, new { fullName = "Other Tenant", email = "other-tenant@example.com", positionTitle = "Cook" }),
            ["POST api/admin/employees/{id:guid}/offboarding/cancel"] = (c, t) => CorrectionKit.CancelAsync(c, t.EmployeeId),
            ["PUT api/admin/employees/{id:guid}/right-to-work"] = (c, t) => c.PutAsJsonAsync(RightToWorkKit.Url(t.EmployeeId), RightToWorkKit.Body("NzCitizen", null, 1)),
            ["PUT api/admin/employees/{id:guid}/offboarding"] = (c, t) => CorrectionKit.ChangeLastDayAsync(c, t.EmployeeId, OffboardingDate),
            ["POST api/admin/candidates/{id:guid}/documents"] = (c, t) => ReviewTestKit.PostAdminUploadAsync(c, t.CandidateId, PortalTestKit.Pdf(), 6),
            ["GET api/admin/candidates/{id:guid}/hs-acknowledgement"] = (c, t) => c.GetAsync($"/api/admin/candidates/{t.CandidateId}/hs-acknowledgement"),
            ["POST api/admin/candidates/{id:guid}/activate"] = (c, t) => ActivationKit.PostActivateAsync(c, t.CandidateId),
            ["GET api/admin/employees/{id:guid}"] = (c, t) => c.GetAsync($"{EmployeesUrl}/{t.EmployeeId}"),
            ["PUT api/admin/employees/{id:guid}"] = (c, t) => PutAsync(c, t.EmployeeId, ValidUpdate()),
            ["POST api/admin/employees/{id:guid}/offboarding"] = (c, t) => c.PostAsJsonAsync(OffboardingUrl(t.EmployeeId), new { offboardingDate = OffboardingDate }),
            ["POST api/admin/employees/{id:guid}/offboarding/complete"] = (c, t) => c.PostAsync(CompleteUrl(t.EmployeeId), null),
            ["POST api/admin/candidates/{id:guid}/personal-details"] = (c, t) => c.PostAsJsonAsync(SensitiveViewKit.CandidatePersonal(t.CandidateId), new { part = "Identity" }),
            ["POST api/admin/candidates/{id:guid}/health-details"] = (c, t) => c.PostAsync(SensitiveViewKit.CandidateHealth(t.CandidateId), null),
            ["POST api/admin/candidates/{id:guid}/pay-rate"] = (c, t) => c.PostAsJsonAsync(SensitiveViewKit.CandidatePay(t.CandidateId), new { purpose = "Show" }),
            ["GET api/admin/candidates/{id:guid}/sensitive-views"] = (c, t) => c.GetAsync(SensitiveViewKit.CandidateLog(t.CandidateId)),
            ["POST api/admin/employees/{id:guid}/personal-details"] = (c, t) => c.PostAsJsonAsync(SensitiveViewKit.EmployeePersonal(t.EmployeeId), new { part = "PersonalDetails", purpose = "Show" }),
            ["GET api/admin/employees/{id:guid}/sensitive-views"] = (c, t) => c.GetAsync(SensitiveViewKit.EmployeeLog(t.EmployeeId)),
            ["POST api/admin/employees/{id:guid}/documents"] = (c, t) => EmployeeUploadKit.PostEmployeeUploadAsync(c, t.EmployeeId, PortalTestKit.Pdf(), 6),
            ["POST api/admin/employees/{id:guid}/sites"] = (c, t) => EmployeeSiteKit.AssignAsync(c, t.EmployeeId, EmployeeSiteKit.AssignBody(t.SiteId)),
            ["POST api/admin/employees/{id:guid}/sites/{assignmentId:guid}/end"] = (c, t) => EmployeeSiteKit.EndAsync(c, t.EmployeeId, t.AssignmentId),
            ["GET api/admin/employees/{employeeId:guid}/contracts"] = (c, t) => c.GetAsync(ContractsUrl(t.EmployeeId)),
            ["POST api/admin/employees/{employeeId:guid}/contracts"] = (c, t) => PostContractAsync(c, t.EmployeeId, PortalTestKit.Pdf()),
            ["POST api/admin/contracts/{id:guid}/send"] = (c, t) => SendAsync(c, t.ContractId),
            ["POST api/admin/contracts/{id:guid}/signed"] = (c, t) => SignAsync(c, t.ContractId, PortalTestKit.Pdf()),
            ["POST api/admin/contracts/{id:guid}/cancel"] = (c, t) => CancelAsync(c, t.ContractId),
            ["GET api/admin/contract-templates/{id:guid}"] = (c, t) => c.GetAsync($"/api/admin/contract-templates/{t.TemplateId}"),
            ["POST api/admin/contract-templates/{id:guid}/versions"] = (c, t) => ContractTemplateKit.PublishAsync(c, t.TemplateId, ContractTemplateKit.Docx("other")),
            ["POST api/admin/contract-templates/{id:guid}/active"] = (c, t) => ContractTemplateKit.SetActiveAsync(c, t.TemplateId, false),
            ["GET api/admin/documents/{id:guid}/content"] = (c, t) => c.GetAsync($"/api/admin/documents/{t.DocumentId}/content"),
            ["POST api/admin/email-outbox/{id:guid}/retry"] = (c, t) => c.PostAsync($"/api/admin/email-outbox/{t.OutboxJobId}/retry", null),
            ["GET api/admin/hs-documents/{id:guid}"] = (c, t) => c.GetAsync($"/api/admin/hs-documents/{t.HsDocumentId}"),
            ["POST api/admin/hs-documents/{id:guid}/versions"] = (c, t) => HsDocumentKit.PublishAsync(c, t.HsDocumentId, PortalTestKit.Pdf()),
            ["POST api/admin/hs-documents/{id:guid}/active"] = (c, t) => HsDocumentKit.SetActiveAsync(c, t.HsDocumentId, false),
            ["POST api/admin/hs-documents/{id:guid}/assignments"] = (c, t) => HsDocumentKit.AssignHsAsync(c, t.HsDocumentId, new { employeeIds = new[] { t.EmployeeId } }),
            ["GET api/admin/employees/{employeeId:guid}/hs-acknowledgements"] = (c, t) => c.GetAsync($"{EmployeesUrl}/{t.EmployeeId}/hs-acknowledgements"),
            ["POST api/admin/employees/{employeeId:guid}/hs-link"] = (c, t) => c.PostAsync(OutboxKit.LinkUrl(t.EmployeeId), null),
            ["POST api/admin/employees/{employeeId:guid}/hs-link/email"] = (c, t) => c.PostAsync(OutboxKit.EmailUrl(t.EmployeeId), null),
            ["GET api/admin/sites/{id:guid}"] = (c, t) => c.GetAsync($"/api/admin/sites/{t.SiteId}"),
            ["GET api/admin/sites/{id:guid}/assignments"] = (c, t) => c.GetAsync($"/api/admin/sites/{t.SiteId}/assignments"),
            ["PUT api/admin/sites/{id:guid}"] = (c, t) => c.PutAsJsonAsync($"/api/admin/sites/{t.SiteId}", new { name = "Renamed by another tenant", address = "" }),
            ["PUT api/admin/sites/{id:guid}/active"] = (c, t) => c.PutAsJsonAsync($"/api/admin/sites/{t.SiteId}/active", new { isActive = false }),
            ["POST api/admin/members/invitations/{id:guid}/resend"] = (c, t) => MembersKit.PostAsync(c, t.InvitationId, "resend"),
            ["POST api/admin/members/invitations/{id:guid}/revoke"] = (c, t) => MembersKit.PostAsync(c, t.InvitationId, "revoke"),
            ["PUT api/admin/members/{userId:guid}/role"] = (c, t) => MembersKit.ChangeRoleAsync(c, t.MemberUserId, Guid.NewGuid()),
            ["PUT api/admin/members/{userId:guid}/sites"] = (c, t) => MembersKit.SetSitesAsync(c, t.MemberUserId),
            ["DELETE api/admin/members/{userId:guid}"] = (c, t) => c.DeleteAsync($"/api/admin/members/{t.MemberUserId}"),
            ["PUT api/admin/roles/{id:guid}"] = (c, t) => RolesKit.UpdateRoleAsync(c, t.RoleId, "Renamed by another tenant", 1, "sites.read"),
            ["DELETE api/admin/roles/{id:guid}"] = (c, t) => RolesKit.DeleteRoleAsync(c, t.RoleId),
        };

    /// <summary>A problem body without its trace id, which differs per request: what must be equal for "the same as an unknown id".</summary>
    public static string WithoutTrace(string body) => System.Text.RegularExpressions.Regex.Replace(body, "\"traceId\":\"[^\"]*\"", string.Empty);

    /// <summary>
    /// The routes that take two record ids, and the field of the first tenant's data that the second tenant's id replaces: the owner of
    /// one id is named with the id of another tenant's record (AC-29.16, "A's employee with B's assignment").
    /// </summary>
    public static readonly IReadOnlyDictionary<string, Func<TenantData, TenantData, TenantData>> MixedIds =
        new Dictionary<string, Func<TenantData, TenantData, TenantData>>(StringComparer.OrdinalIgnoreCase)
        {
            ["POST api/admin/employees/{id:guid}/sites/{assignmentId:guid}/end"] = (own, other) => own with { AssignmentId = other.AssignmentId },
        };

    /// <summary>
    /// Every admin route of the application that names a record, as <c>METHOD pattern</c>: any route parameter counts, whatever its
    /// constraint. The one exemption is <c>{key}</c> of the email templates, which names a template kind (an enum), not a record.
    /// </summary>
    public static IReadOnlyList<string> RoutesWithIds(ApiFactory factory, int atLeast = 1) =>
        [.. factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText is { } text && text.StartsWith("api/admin/", StringComparison.Ordinal)
                && RecordParameters(endpoint) >= atLeast)
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods
                .Select(method => $"{method} {endpoint.RoutePattern.RawText}"))
            .Distinct().Order()];

    private static int RecordParameters(RouteEndpoint endpoint) =>
        endpoint.RoutePattern.Parameters.Count(parameter =>
            !(parameter.Name == "key" && endpoint.RoutePattern.RawText!.StartsWith("api/admin/email-templates/", StringComparison.Ordinal)));
}
