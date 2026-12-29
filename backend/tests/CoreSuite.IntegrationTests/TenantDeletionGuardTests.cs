using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Identity.Features.Me;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>A company that is leaving is closed to everything but its export (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public partial class TenantDeletionGuardTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-60.5")]
    public async Task Of_all_member_routes_only_the_export_answers()
    {
        var company = await factory.NewExportCompanyAsync();
        await factory.RequestAsync(company.TenantId, "now()");
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<TenantAccessAttribute>()?.Mode == TenantAccessMode.Member)
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                .Select(method => (Method: method, Route: endpoint.RoutePattern.RawText!)))
            .ToList();
        var open = new List<string>();

        foreach (var (method, route) in routes)
        {
            var url = "/" + RouteParameter().Replace(route, Guid.NewGuid().ToString());
            using var response = await SendAsync(company.Client, method, url);
            var body = await response.Content.ReadAsStringAsync();
            if (response.StatusCode != HttpStatusCode.Forbidden || !body.Contains("tenant_leaving", StringComparison.Ordinal))
            {
                open.Add($"{method} {route}");
            }
        }

        Assert.True(routes.Count > 50);
        Assert.Equal(["GET api/admin/data-exports", "POST api/admin/data-exports"], open.Order(StringComparer.Ordinal));
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();

    // An upload route takes only a multipart body: with another one it is not reached at all (415).
    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url)
    {
        using var json = new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) };
        var response = await client.SendAsync(json);
        if (response.StatusCode != HttpStatusCode.UnsupportedMediaType)
        {
            return response;
        }

        response.Dispose();
        using var form = new MultipartFormDataContent { { new ByteArrayContent([1]), "file", "a.pdf" } };
        using var upload = new HttpRequestMessage(new HttpMethod(method), url) { Content = form };
        return await client.SendAsync(upload);
    }

    [Fact]
    [Trait("AC", "AC-60.6")]
    public async Task A_suspended_and_expired_company_that_is_leaving_can_still_be_exported_by_who_may()
    {
        var company = await factory.NewExportCompanyAsync();
        var member = await factory.MemberOfAsync(company.TenantId);
        using var plain = await factory.SignInAsync(member, company.TenantId);
        await factory.OwnerExecuteAsync(
            $"UPDATE identity.tenants SET status = 'Suspended', expires_at = '2020-01-01T00:00:00Z' WHERE id = '{company.TenantId}'");
        await factory.RequestAsync(company.TenantId, "now()");

        var export = await factory.ExportAsync(company);

        Assert.Contains("data/json/sites.json", export.Keys);
        using var denied = await plain.GetAsync(DataExportKit.Url);
        Assert.Contains("permission_denied", await denied.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var me = await plain.GetAsync("/api/admin/me");
        var tenant = (await me.Content.ReadFromJsonAsync<MeResponse>())!.Tenants.Single(one => one.Id == company.TenantId);
        Assert.False(tenant.HasAccess);
        Assert.NotNull(tenant.DeletionDueAt);
    }

    [Fact]
    [Trait("AC", "AC-60.5")]
    public async Task A_portal_link_of_a_leaving_company_shows_the_neutral_page()
    {
        var company = await factory.NewExportCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        await ContractTemplateKit.EnsureActiveTemplateAsync(company.Client);
        var (_, token) = await factory.NewCandidateInAsync(company.Client, CoreSuite.Modules.Hr.Candidates.CandidateStatus.Invited);
        await factory.RequestAsync(company.TenantId, "now()");
        using var anonymous = factory.CreateDefaultClient();

        using var response = await anonymous.GetAsync($"/api/public/candidates/{token}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("unavailable", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-60.8")]
    public async Task The_platform_changes_nothing_of_a_leaving_company_but_may_reset_two_factors()
    {
        var company = await factory.NewExportCompanyAsync();
        var member = await factory.MemberOfAsync(company.TenantId);
        using var session = await factory.SignInAsync(member, company.TenantId);
        var administrator = await factory.PlatformAdminAsync();
        using (var invited = await PlatformKit.InviteOwnerAsync(administrator, company.TenantId, MembersKit.NewEmail(), "Handover"))
        {
            invited.EnsureSuccessStatusCode();
        }

        await factory.RequestAsync(company.TenantId, "now()");
        var id = company.TenantId;
        var version = (await PlatformKit.GetAsync(administrator, id)).Version;

        var responses = new[]
        {
            await PlatformKit.RenameAsync(administrator, id, PlatformKit.NewName(), version),
            await PlatformKit.StatusAsync(administrator, id, "Active", version),
            await PlatformKit.ExpiryAsync(administrator, id, null, version),
            await PlatformKit.ReplyToAsync(administrator, id, "a@coresuite.test", version),
            await PlatformKit.InviteOwnerAsync(administrator, id, MembersKit.NewEmail(), "Handover"),
            await administrator.PostAsync($"{PlatformKit.Url}/{id}/owner-invitation/resend", null),
            await administrator.DeleteAsync($"{PlatformKit.Url}/{id}/owner-invitation"),
        };

        foreach (var response in responses)
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
                Assert.Contains("tenant_leaving", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            }
        }

        using var reset = await PlatformKit.ResetTwoFactorAsync(administrator, id, member.Id, "Lost phone");
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
    }
}
