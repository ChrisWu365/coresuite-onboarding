using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.PagedListKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What a limited member sees and does (slice 55): own people only, and a foreign id answers like an unknown one.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public partial class SiteLimitAccessTests(ApiFactory factory)
{
    private static Task<SiteCompany>? built;

    private async Task<SiteCompany> CompanyAsync()
    {
        var company = await (built ??= factory.NewSiteCompanyAsync());
        await factory.LimitAsync(company, company.SiteA);
        return company;
    }

    [Fact]
    [Trait("AC", "AC-55.12")]
    [Trait("AC", "AC-55.13")]
    public async Task Lists_pickers_ids_sites_and_the_dashboard_hold_only_own_people()
    {
        var company = await CompanyAsync();
        string[] urls = [Employees, $"{Employees}/ids", Choices, "/api/admin/sites", $"/api/admin/sites/{company.SiteA}/assignments",
            "/api/admin/hs-documents", $"/api/admin/hs-documents/{company.HsDocumentId}", "/api/admin/dashboard/overview",
            "/api/admin/dashboard/attention-counts", $"{Employees}?withoutSite=true"];
        foreach (var url in urls)
        {
            var body = await BodyAsync(company.Client, url);
            foreach (var person in company.Unseen)
            {
                Assert.DoesNotContain(person.Id.ToString(), body, StringComparison.Ordinal);
                Assert.DoesNotContain(person.Email, body, StringComparison.OrdinalIgnoreCase);
            }

            Assert.DoesNotContain(company.SiteB.ToString(), body, StringComparison.Ordinal);
        }

        var listed = await BodyAsync(company.Client, Employees);
        Assert.All(company.Seen, person => Assert.Contains(person.Id.ToString(), listed, StringComparison.Ordinal));
        Assert.Equal(3, JsonDocument.Parse(listed).RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            await BodyAsync(company.Client, $"{Employees}?siteId={Guid.NewGuid()}"),
            await BodyAsync(company.Client, $"{Employees}?siteId={company.SiteB}"));
    }

    [Fact]
    [Trait("AC", "AC-55.14")]
    public async Task A_foreign_person_site_or_file_answers_like_an_unknown_one_on_every_open_endpoint()
    {
        var company = await CompanyAsync();
        var hs = company.HsDocumentId;
        (HttpMethod Method, Func<Guid, string> Url, Func<Guid, object?> Body, Guid Foreign)[] calls =
        [
            (HttpMethod.Get, id => $"{Employees}/{id}", _ => null, company.Other.Id),
            (HttpMethod.Get, id => $"{Employees}/{id}/hs-acknowledgements", _ => null, company.Other.Id),
            (HttpMethod.Post, id => $"{Employees}/{id}/hs-link/email", _ => null, company.Other.Id),
            (HttpMethod.Post, _ => $"/api/admin/hs-documents/{hs}/assignments", id => new { employeeIds = new[] { id } }, company.Other.Id),
            (HttpMethod.Post, _ => BulkKit.DocumentsUrl, id => new { employeeIds = new[] { id }, hsDocumentIds = new[] { hs }, validateOnly = false }, company.Other.Id),
            (HttpMethod.Post, _ => BulkKit.LinksUrl, id => new { employeeIds = new[] { id }, validateOnly = false }, company.Other.Id),
            (HttpMethod.Get, id => $"/api/admin/sites/{id}", _ => null, company.SiteB),
            (HttpMethod.Get, id => $"/api/admin/sites/{id}/assignments", _ => null, company.SiteB),
            (HttpMethod.Get, id => $"/api/admin/documents/{id}/content", _ => null, Guid.NewGuid()),
        ];
        foreach (var call in calls)
        {
            var unknown = Guid.NewGuid();
            var expected = await AnswerAsync(company.Client, call.Method, call.Url(unknown), call.Body(unknown), unknown);
            var actual = await AnswerAsync(company.Client, call.Method, call.Url(call.Foreign), call.Body(call.Foreign), call.Foreign);
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    [Trait("AC", "AC-55.15")]
    [Trait("AC", "AC-55.16")]
    [Trait("AC", "AC-55.27")]
    public async Task The_page_of_a_person_is_shortened_and_contact_waits_for_the_first_day()
    {
        var company = await CompanyAsync();

        var both = await BodyAsync(company.Client, $"{Employees}/{company.Both.Id}");
        var root = JsonDocument.Parse(both).RootElement;
        Assert.Equal(["Personal", "Health", "Pay", "Records"], Names(root, "withheld"));
        Assert.Single(root.GetProperty("assignments").EnumerateArray());
        Assert.DoesNotContain(company.SiteB.ToString(), both, StringComparison.Ordinal);
        foreach (var hidden in new[] { "candidateId", "payroll", "offboardingNotes", "rehireOf", "rehiredAs", "contactFrom" })
        {
            Assert.Equal(JsonValueKind.Null, root.GetProperty(hidden).ValueKind);
        }

        Assert.Equal(0, root.GetProperty("documents").GetArrayLength() + root.GetProperty("history").GetArrayLength());
        Assert.NotEqual(JsonValueKind.Null, root.GetProperty("phone").ValueKind);

        var planned = JsonDocument.Parse(await BodyAsync(company.Client, $"{Employees}/{company.Planned.Id}")).RootElement;
        Assert.Contains("Contact", Names(planned, "withheld"));
        Assert.Equal(SiteLimitKit.Later, planned.GetProperty("contactFrom").GetString());
        foreach (var hidden in new[] { "phone", "emergencyContactName", "emergencyContactPhone", "emergencyContactRelationship" })
        {
            Assert.Equal(JsonValueKind.Null, planned.GetProperty(hidden).ValueKind);
        }
    }

    [Fact]
    [Trait("AC", "AC-55.11")]
    [Trait("AC", "AC-55.17")]
    public async Task The_supervisor_assigns_to_own_people_while_company_wide_and_record_work_is_refused()
    {
        var company = await CompanyAsync();

        using var all = await company.Client.PostAsJsonAsync($"/api/admin/hs-documents/{company.HsDocumentId}/assignments", new { all = true });
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        var outcome = JsonDocument.Parse(await all.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(3, outcome.GetProperty("assignedCount").GetInt32() + outcome.GetProperty("alreadyAssignedCount").GetInt32());
        using var email = await company.Client.PostAsync($"{Employees}/{company.Own.Id}/hs-link/email", null);
        Assert.Equal(HttpStatusCode.Accepted, email.StatusCode);

        foreach (var (method, url) in new (HttpMethod, string)[]
        {
            (HttpMethod.Post, $"{Employees}/{company.Own.Id}/hs-link"), (HttpMethod.Post, "/api/admin/hs-documents"),
            (HttpMethod.Post, $"/api/admin/hs-documents/{company.HsDocumentId}/active"), (HttpMethod.Get, "/api/admin/dashboard/activity"),
            (HttpMethod.Get, "/api/admin/dashboard/setup"), (HttpMethod.Get, $"{Employees}?task=RightToWorkMissing"),
            (HttpMethod.Get, $"{Employees}/ids?task=LastDayPassed"),
        })
        {
            using var request = new HttpRequestMessage(method, url);
            using var response = await company.Client.SendAsync(request);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {url}: {(int)response.StatusCode}");
        }

        var overview = JsonDocument.Parse(await BodyAsync(company.Client, "/api/admin/dashboard/overview")).RootElement;
        Assert.Equal(JsonValueKind.Null, overview.GetProperty("workforce").GetProperty("notAssigned").ValueKind);
        Assert.Equal(0, overview.GetProperty("unassigned").GetArrayLength());
        Assert.All(overview.GetProperty("compliance").EnumerateArray(),
            task => Assert.StartsWith("Hs", task.GetProperty("kind").GetString(), StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-55.9")]
    [Trait("AC", "AC-55.12")]
    [Trait("AC", "AC-55.18")]
    [Trait("AC", "AC-55.19")]
    [Trait("AC", "AC-55.22")]
    public async Task A_change_holds_for_the_next_request_in_this_company_only()
    {
        var company = await CompanyAsync();
        var second = await factory.CreateTenantAsync();
        await factory.AddMemberAsync(second, company.Supervisor.Id, CoreSuite.Modules.Identity.Tenants.SystemRole.Admin);

        var me = JsonDocument.Parse(await BodyAsync(company.Client, "/api/admin/me")).RootElement;
        var tenants = me.GetProperty("tenants").EnumerateArray().ToDictionary(row => row.GetProperty("id").GetString()!);
        Assert.Equal(["employees.read", "hs.manage", "hs.read", "sites.read"], Names(tenants[company.TenantId], "permissions").Order(StringComparer.Ordinal));
        Assert.Equal(1, tenants[company.TenantId].GetProperty("siteCount").GetInt32());
        Assert.False(tenants[second].GetProperty("siteLimited").GetBoolean());
        using (var other = await TenantKit.SendAsync(company.Client, HttpMethod.Get, "/api/admin/members", second))
        {
            Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        }

        await factory.LimitAsync(company, company.SiteB);
        Assert.Equal(2, await TotalAsync(company.Client));
        await factory.LimitAsync(company);
        Assert.Equal(0, await TotalAsync(company.Client));
        await factory.LimitAsync(company, company.SiteB);
        using (await SetActiveAsync(company.Owner, company.SiteB, false, endActiveAssignments: true))
        {
            Assert.Equal(0, await TotalAsync(company.Client));
        }

        using (await SetActiveAsync(company.Owner, company.SiteB, true))
        {
            await AssignOkAsync(company.Owner, company.Other.Id, company.SiteB);
            await AssignOkAsync(company.Owner, company.Both.Id, company.SiteB);
        }

        await factory.UnlimitAsync(company);
        Assert.Equal(6, await TotalAsync(company.Client));
    }

    private static async Task<int> TotalAsync(HttpClient client) =>
        JsonDocument.Parse(await BodyAsync(client, Employees)).RootElement.GetProperty("totalCount").GetInt32();

    private static string[] Names(JsonElement element, string property) =>
        [.. element.GetProperty(property).EnumerateArray().Select(value => value.GetString()!)];

    private static async Task<string> BodyAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"GET {url}: {(int)response.StatusCode}");
        return await response.Content.ReadAsStringAsync();
    }

    // Status and body, without what differs between any two requests: the trace id and the id that was asked for.
    private static async Task<string> AnswerAsync(HttpClient client, HttpMethod method, string url, object? body, Guid asked)
    {
        using var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        using var response = await client.SendAsync(request);
        var text = TraceId().Replace(await response.Content.ReadAsStringAsync(), string.Empty);
        return $"{(int)response.StatusCode} {text.Replace(asked.ToString(), "<id>", StringComparison.Ordinal)}";
    }

    [GeneratedRegex("\"traceId\":\"[^\"]*\"")]
    private static partial Regex TraceId();
}
