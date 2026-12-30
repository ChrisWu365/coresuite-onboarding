using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>One person of a <see cref="SiteCompany"/>.</summary>
internal sealed record SitePerson(Guid Id, string Name, string Email);

/// <summary>
/// A company of its own with two sites and a supervisor (role <c>Admin</c>, limited per test): <c>Own</c> works at site A,
/// <c>Other</c> at B, <c>Planned</c> starts at A later, <c>Ended</c> has left A, <c>Nowhere</c> has no site, <c>Both</c> is at A and B.
/// </summary>
internal sealed record SiteCompany(
    string TenantId, HttpClient Owner, KitUser OwnerUser, KitUser Supervisor, HttpClient Client, Guid SiteA, Guid SiteB,
    SitePerson Own, SitePerson Other, SitePerson Planned, SitePerson Ended, SitePerson Nowhere, SitePerson Both, Guid HsDocumentId)
{
    public IEnumerable<SitePerson> Seen => [Own, Planned, Both];

    public IEnumerable<SitePerson> Unseen => [Other, Ended, Nowhere];
}

internal static class SiteLimitKit
{
    public static readonly string Later = NzToday().AddDays(20).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public static async Task<SiteCompany> NewSiteCompanyAsync(this ApiFactory factory)
    {
        var tenantId = await factory.CreateTenantAsync();
        var ownerUser = await factory.CreateMemberAsync(tenantId, SystemRole.Owner);
        var supervisor = await factory.CreateMemberAsync(tenantId, SystemRole.Admin);
        var owner = await factory.SignInAsync(ownerUser, tenantId);
        var client = await factory.SignInAsync(supervisor, tenantId);
        using var working = TenantScopeKit.Working(tenantId);
        // A company made straight in the database has no email templates and no contract template yet.
        await factory.Services.InitializeHrModuleAsync();
        await ContractTemplateKit.EnsureActiveTemplateAsync(owner);
        var a = (await owner.NewSiteAsync()).Id;
        var b = (await owner.NewSiteAsync()).Id;
        var own = await factory.PersonAsync(owner);
        var other = await factory.PersonAsync(owner);
        var planned = await factory.PersonAsync(owner);
        var ended = await factory.PersonAsync(owner);
        var nowhere = await factory.PersonAsync(owner);
        var both = await factory.PersonAsync(owner);
        await AssignOkAsync(owner, own.Id, a);
        await AssignOkAsync(owner, other.Id, b);
        await AssignOkAsync(owner, planned.Id, a, Later);
        var left = await AssignOkAsync(owner, ended.Id, a);
        using var end = await EndAsync(owner, ended.Id, left.Id);
        Assert.Equal(HttpStatusCode.OK, end.StatusCode);
        await AssignOkAsync(owner, both.Id, a);
        await AssignOkAsync(owner, both.Id, b);
        var hs = await HsDocumentKit.CreateHsOkAsync(owner);
        await HsDocumentKit.AssignHsOkAsync(owner, hs.Id, own.Id, other.Id);
        return new SiteCompany(tenantId, owner, ownerUser, supervisor, client, a, b, own, other, planned, ended, nowhere, both, hs.Id);
    }

    public static async Task<SitePerson> PersonAsync(this ApiFactory factory, HttpClient admin)
    {
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var detail = await EmployeeTestKit.GetDetailAsync(admin, employee.Id);
        return new SitePerson(detail.Id, detail.FullName, detail.Email);
    }

    /// <summary>Writes the limit straight to the membership, so tests of reading do not depend on the endpoint that sets it.</summary>
    public static Task LimitAsync(this ApiFactory factory, SiteCompany company, params Guid[] siteIds) =>
        factory.WriteLimitAsync(company.TenantId, company.Supervisor.Id, true, siteIds);

    public static Task UnlimitAsync(this ApiFactory factory, SiteCompany company) =>
        factory.WriteLimitAsync(company.TenantId, company.Supervisor.Id, false, []);

    public static Task<int> WriteLimitAsync(this ApiFactory factory, string tenantId, Guid userId, bool limited, Guid[] siteIds) =>
        factory.InDbAsync(db => db.TenantMembers.Where(member => member.TenantId == tenantId && member.UserId == userId)
            .ExecuteUpdateAsync(update => update.SetProperty(member => member.SiteLimited, limited).SetProperty(member => member.SiteIds, siteIds)));
}
