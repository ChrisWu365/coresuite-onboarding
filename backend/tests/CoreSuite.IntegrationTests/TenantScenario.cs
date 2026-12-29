using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>One of the two tenants of an isolation test with a record of every kind an admin route can name.</summary>
internal sealed record TenantData(
    string TenantId, HttpClient Admin, Guid SiteId, Guid TemplateId, Guid HsDocumentId, Guid EmployeeId, string EmployeeEmail,
    Guid AssignmentId, Guid ContractId, Guid DocumentId, Guid OutboxJobId, Guid CandidateId, string LinkToken, string HsToken, string SharedSiteName, Guid InvitationId, Guid MemberUserId, Guid RoleId);

/// <summary>Tenant A (the default tenant, the seeded admin) and a new tenant B, each with data of every kind (AC-29.15 onwards).</summary>
internal sealed record TwoTenants(TenantData A, TenantData B)
{
    public const string SharedName = "Auckland";
}

internal static class TenantScenario
{
    private static readonly ConcurrentDictionary<ApiFactory, Lazy<Task<TwoTenants>>> Built = new();

    /// <summary>Built once per factory (the data takes a few seconds); the tests only read from it or use records of their own.</summary>
    public static Task<TwoTenants> TwoTenantsAsync(this ApiFactory factory) =>
        Built.GetOrAdd(factory, key => new Lazy<Task<TwoTenants>>(() => BuildAsync(key))).Value;

    private static async Task<TwoTenants> BuildAsync(ApiFactory factory)
    {
        var adminA = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var tenantB = await factory.CreateTenantAsync($"Tenant B {Guid.NewGuid():N}"[..20]);
        // Start-up work for every tenant, as a restart would: B gets its email templates.
        await factory.Services.InitializeHrModuleAsync();
        var userB = await factory.CreateAdminAsync(tenantB);
        var adminB = await factory.SignInAsync(userB, tenantB);
        await ContractTemplateKit.EnsureActiveTemplateAsync(adminB);

        var a = await FillAsync(factory, DefaultTenant.Id, adminA);
        var b = await FillAsync(factory, tenantB, adminB);
        return new TwoTenants(a, b);
    }

    internal static async Task<TenantData> FillAsync(ApiFactory factory, string tenantId, HttpClient admin)
    {
        using var working = TenantScopeKit.Working(tenantId);
        using (var shared = await admin.PostAsJsonAsync("/api/admin/sites", new { name = TwoTenants.SharedName, address = "" }))
        {
            // Another test may have made it in the default tenant: the name is only shared, never required to be new.
            Assert.True(shared.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
        }

        var site = await admin.NewSiteAsync();
        var template = await ContractTemplateKit.CreateOkAsync(admin);
        var hs = await HsDocumentKit.CreateHsOkAsync(admin);
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var assignment = await AssignOkAsync(admin, employee.Id, site.Id);
        var contract = await ContractKit.CreateContractOkAsync(admin, employee.Id);
        using var upload = await EmployeeUploadKit.PostEmployeeUploadAsync(admin, employee.Id, PortalTestKit.Pdf(), 6);
        var document = (await upload.Content.ReadFromJsonAsync<DocumentResponse>())!;
        await HsDocumentKit.AssignHsOkAsync(admin, hs.Id, employee.Id);
        // A failed job: the one an admin can retry.
        var job = await factory.AddJobAsync(employee.Id, CoreSuite.Modules.Hr.Outbox.EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);
        var hsToken = await HsPortalKit.LinkTokenAsync(admin, employee.Id);
        var (candidateId, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);
        // A member and an open invitation, for the members routes (slice 33).
        var member = await factory.CreateMemberAsync(tenantId, CoreSuite.Modules.Identity.Tenants.SystemRole.Member);
        var invitation = await MembersKit.InviteOkAsync(admin, MembersKit.NewEmail(), await MembersKit.RoleIdAsync(admin, CoreSuite.Modules.Identity.Tenants.SystemRole.Member));
        var role = await RolesKit.CreateRoleOkAsync(admin, "sites.read");
        return new TenantData(
            tenantId, admin, site.Id, template.Id, hs.Id, employee.Id, employee.Email, assignment.Id, contract.Id, document.Id, job,
            candidateId, token, hsToken, TwoTenants.SharedName, invitation.Id, member.Id, role.Id);
    }
}
