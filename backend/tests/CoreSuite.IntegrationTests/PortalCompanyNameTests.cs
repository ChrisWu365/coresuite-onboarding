using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.HsPortalKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The candidate and H&amp;S pages say which company is asking (slice 42, AC-34.21); a link that opens nothing names no company.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PortalCompanyNameTests(ApiFactory factory)
{
    private const string PortalUrl = PortalTestKit.PortalUrl;

    private Task<string> NameOfAsync(string tenantId) => factory.InDbAsync(db => db.Tenants.AsNoTracking().Where(row => row.Id == tenantId).Select(row => row.Name).SingleAsync());

    private async Task<(Guid Id, string Token)> NewCandidateAsync(TenantData tenant)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        return await factory.NewCandidateInAsync(tenant.Admin, CandidateStatus.Invited);
    }

    // The shared scenario's HsToken is only valid until someone makes the employee a new link (DatabaseStartupTests does): ask for our own.
    private static async Task<string> FreshHsTokenAsync(TenantData tenant)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        return await LinkTokenAsync(tenant.Admin, tenant.EmployeeId);
    }

    [Fact]
    [Trait("AC", "AC-34.21")]
    public async Task Each_link_shows_the_name_of_the_company_that_owns_it_not_the_other_companys()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        using var client = factory.CreateClient();
        var nameA = await NameOfAsync(a.TenantId);
        var nameB = await NameOfAsync(b.TenantId);
        Assert.NotEqual(nameA, nameB);

        var candidateA = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{(await NewCandidateAsync(a)).Token}"))!;
        var candidateB = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{(await NewCandidateAsync(b)).Token}"))!;
        var hsA = await GetPortalOkAsync(client, await FreshHsTokenAsync(a), $"Company A {a.TenantId}, employee {a.EmployeeId}:");
        var hsB = await GetPortalOkAsync(client, await FreshHsTokenAsync(b), $"Company B {b.TenantId}, employee {b.EmployeeId}:");

        Assert.Equal((nameA, nameB, nameA, nameB), (candidateA.CompanyName, candidateB.CompanyName, hsA.CompanyName, hsB.CompanyName));
    }

    [Fact]
    [Trait("AC", "AC-34.21")]
    public async Task A_link_that_is_unknown_or_expired_names_no_company()
    {
        var (a, _) = await factory.TwoTenantsAsync();
        using var client = factory.CreateClient();
        var name = await NameOfAsync(a.TenantId);
        var expiredCandidate = await NewCandidateAsync(a);
        using (TenantScopeKit.Working(a.TenantId))
        {
            await factory.ExpireLinkAsync(expiredCandidate.Id);
        }

        using var unknown = await client.GetAsync($"{PortalUrl}/{Guid.NewGuid():N}");
        using var expired = await client.GetAsync($"{PortalUrl}/{expiredCandidate.Token}");
        using var unknownHs = await client.GetAsync(HsPortalKit.PortalUrl(Guid.NewGuid().ToString("N")));

        foreach (var response in new[] { unknown, expired, unknownHs })
        {
            Assert.False(response.IsSuccessStatusCode);
            Assert.DoesNotContain(name, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }
}
