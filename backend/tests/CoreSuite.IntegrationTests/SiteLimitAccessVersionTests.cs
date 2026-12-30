using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Identity.Tenants;

namespace CoreSuite.IntegrationTests;

/// <summary>The marker that tells the app its access changed (slice 55): the same in <c>me</c> and on every member answer.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteLimitAccessVersionTests(ApiFactory factory)
{
    private const string Header = "X-Access-Version";

    [Fact]
    [Trait("AC", "AC-55.25")]
    public async Task The_marker_changes_with_the_access_and_with_nothing_else()
    {
        var company = await factory.NewSiteCompanyAsync();
        var full = await SameInBothAsync(company);
        using (var me = await company.Client.GetAsync("/api/admin/me"))
        {
            Assert.False(me.Headers.Contains(Header));
        }

        await SetAsync(company, true, company.SiteA, company.SiteB);
        var both = await SameInBothAsync(company);
        Assert.NotEqual(full, both);
        await SetAsync(company, true, company.SiteB, company.SiteA);
        Assert.Equal(both, await SameInBothAsync(company));
        await factory.LimitAsync(company, company.SiteB, company.SiteA);
        Assert.Equal(both, await SameInBothAsync(company));

        await SetAsync(company, true, company.SiteA);
        var a = await SameInBothAsync(company);
        await SetAsync(company, true, company.SiteB);
        var b = await SameInBothAsync(company);
        Assert.Equal(3, new[] { both, a, b }.Distinct().Count());
        Assert.DoesNotContain(company.SiteB.ToString("N")[..12], b, StringComparison.OrdinalIgnoreCase);

        await SetAsync(company, false);
        Assert.Equal(full, await SameInBothAsync(company));

        var member = await MembersKit.RoleIdAsync(company.Owner, SystemRole.Member);
        using var changed = await MembersKit.ChangeRoleAsync(company.Owner, company.Supervisor.Id, member);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.NotEqual(full, await SameInBothAsync(company));
    }

    [Fact]
    [Trait("AC", "AC-55.25")]
    public async Task A_refused_answer_and_a_file_carry_the_marker_too()
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.LimitAsync(company, company.SiteA);
        var version = await InMeAsync(company.Client, company.TenantId);

        using var refused = await company.Client.GetAsync("/api/admin/members");
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(version, Assert.Single(refused.Headers.GetValues(Header)));

        var detail = await HsDocumentKit.GetDetailAsync(company.Owner, company.HsDocumentId);
        using var file = await company.Client.GetAsync($"/api/admin/documents/{detail.Document.CurrentDocument.Id}/content");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal(version, Assert.Single(file.Headers.GetValues(Header)));
    }

    [Fact]
    [Trait("AC", "AC-55.25")]
    public async Task A_leaving_company_answers_with_the_marker_of_me()
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.OwnerExecuteAsync(
            $"UPDATE identity.tenants SET status_before_leaving = status, status = 'Leaving' WHERE id = '{company.TenantId}'");

        using var exports = await company.Owner.GetAsync("/api/admin/data-exports");

        Assert.Equal(HttpStatusCode.OK, exports.StatusCode);
        Assert.Equal(await InMeAsync(company.Owner, company.TenantId), Assert.Single(exports.Headers.GetValues(Header)));
    }

    private static async Task SetAsync(SiteCompany company, bool limited, params Guid[] sites)
    {
        using var set = await MembersKit.SetSitesAsync(company.Owner, company.Supervisor.Id, limited, sites);
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
    }

    private static async Task<string> SameInBothAsync(SiteCompany company)
    {
        using var response = await company.Client.GetAsync("/api/admin/sites");
        var header = Assert.Single(response.Headers.GetValues(Header));
        Assert.Equal(await InMeAsync(company.Client, company.TenantId), header);
        return header;
    }

    private static async Task<string> InMeAsync(HttpClient client, string tenantId)
    {
        using var response = await client.GetAsync("/api/admin/me");
        var tenants = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("tenants");
        return tenants.EnumerateArray().Single(row => row.GetProperty("id").GetString() == tenantId).GetProperty("accessVersion").GetString()!;
    }
}
