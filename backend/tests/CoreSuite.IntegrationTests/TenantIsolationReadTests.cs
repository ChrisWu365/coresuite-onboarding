using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.ContractTemplates;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.Features.Sites;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>What a user of one tenant sees and can reach of another tenant's records: nothing (AC-29.15, AC-29.16).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantIsolationReadTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-29.15")]
    public async Task Every_list_shows_the_rows_of_the_users_tenant_only()
    {
        var (a, b) = await factory.TwoTenantsAsync();

        var sitesB = (await b.Admin.GetFromJsonAsync<List<SiteResponse>>("/api/admin/sites"))!;
        var employeesB = (await b.Admin.GetFromJsonAsync<List<EmployeeSummary>>("/api/admin/employees"))!;
        var candidatesB = (await b.Admin.GetFromJsonAsync<List<CandidateSummary>>("/api/admin/candidates"))!;
        var templatesB = (await b.Admin.GetFromJsonAsync<List<ContractTemplateResponse>>("/api/admin/contract-templates"))!;
        var hsB = (await b.Admin.GetFromJsonAsync<List<HsDocumentResponse>>("/api/admin/hs-documents"))!;
        // B is a new tenant: nothing of A's (A's lists hold every other test's rows).
        Assert.Equal(new[] { b.SiteId }.Concat(sitesB.Where(site => site.Name == TwoTenants.SharedName).Select(site => site.Id)).Order(), sitesB.Select(site => site.Id).Order());
        // Other tests add employees to B too: the list must be exactly B's rows in the database, which hold none of A's.
        List<Guid> idsOfB;
        using (TenantScopeKit.Working(b.TenantId))
        {
            idsOfB = await factory.QueryAsync(db => db.Employees.AsNoTracking().Select(employee => employee.Id).ToListAsync());
        }

        Assert.Contains(b.EmployeeId, idsOfB);
        Assert.DoesNotContain(a.EmployeeId, idsOfB);
        Assert.Equal(idsOfB.Order(), employeesB.Select(employee => employee.Id).Order());
        Assert.DoesNotContain(candidatesB, candidate => candidate.Id == a.CandidateId);
        Assert.Contains(candidatesB, candidate => candidate.Id == b.CandidateId);
        Assert.Contains(templatesB, template => template.Id == b.TemplateId);
        Assert.DoesNotContain(templatesB, template => template.Id == a.TemplateId);
        Assert.Contains(hsB, document => document.Id == b.HsDocumentId);
        Assert.DoesNotContain(hsB, document => document.Id == a.HsDocumentId);

        var sitesA = (await a.Admin.GetFromJsonAsync<List<SiteResponse>>("/api/admin/sites"))!;
        var employeesA = (await a.Admin.GetFromJsonAsync<List<EmployeeSummary>>("/api/admin/employees"))!;
        Assert.DoesNotContain(sitesA, site => site.Id == b.SiteId);
        Assert.DoesNotContain(employeesA, employee => employee.Id == b.EmployeeId);
    }

    [Fact]
    [Trait("AC", "AC-29.16")]
    public async Task Every_admin_route_that_takes_an_id_is_covered_by_the_isolation_test()
    {
        var routes = TenantRoutes.RoutesWithIds(factory);

        Assert.True(routes.Count >= 30, $"Only {routes.Count} routes found.");
        Assert.Empty(routes.Except(TenantRoutes.Requests.Keys, StringComparer.OrdinalIgnoreCase));
        Assert.Empty(TenantRoutes.Requests.Keys.Except(routes, StringComparer.OrdinalIgnoreCase));
        // A route with two ids needs the case where the first belongs to the user's tenant and the second to the other one.
        Assert.Equal(
            TenantRoutes.RoutesWithIds(factory, atLeast: 2).Select(route => route.ToUpperInvariant()),
            TenantRoutes.MixedIds.Keys.Select(route => route.ToUpperInvariant()).Order());
        await Task.CompletedTask;
    }

    [Fact]
    [Trait("AC", "AC-29.16")]
    public async Task Another_tenants_record_is_answered_like_one_that_does_not_exist_and_nothing_of_it_changes()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var unknown = Unknown(b);
        var before = await SnapshotAsync(b.TenantId);

        var answers = new List<string>();
        foreach (var (route, send) in TenantRoutes.Requests)
        {
            using var expected = await send(a.Admin, unknown);
            using var actual = await send(a.Admin, b);
            answers.AddRange(await DifferencesAsync(route, expected, actual));
        }

        Assert.True(answers.Count == 0, string.Join(Environment.NewLine, answers));
        Assert.Equal(before, await SnapshotAsync(b.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-29.16")]
    public async Task A_route_with_two_ids_answers_404_when_the_second_belongs_to_another_tenant()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var before = await SnapshotAsync(b.TenantId);

        var answers = new List<string>();
        foreach (var (route, mix) in TenantRoutes.MixedIds)
        {
            // A's employee with B's assignment, against A's employee with an assignment that does not exist.
            using var expected = await TenantRoutes.Requests[route](a.Admin, mix(a, Unknown(b)));
            using var actual = await TenantRoutes.Requests[route](a.Admin, mix(a, b));
            answers.AddRange(await DifferencesAsync(route, expected, actual));
        }

        Assert.True(answers.Count == 0, string.Join(Environment.NewLine, answers));
        Assert.Equal(before, await SnapshotAsync(b.TenantId));
    }

    private static TenantData Unknown(TenantData of) => of with
    {
        SiteId = Guid.NewGuid(),
        TemplateId = Guid.NewGuid(),
        HsDocumentId = Guid.NewGuid(),
        EmployeeId = Guid.NewGuid(),
        AssignmentId = Guid.NewGuid(),
        ContractId = Guid.NewGuid(),
        DocumentId = Guid.NewGuid(),
        OutboxJobId = Guid.NewGuid(),
        CandidateId = Guid.NewGuid(),
    };

    // Both answers must be 404 with the same body (the trace id apart): a 400 from body validation would hide a leak.
    private static async Task<List<string>> DifferencesAsync(string route, HttpResponseMessage expected, HttpResponseMessage actual)
    {
        var found = new List<string>();
        var expectedBody = TenantRoutes.WithoutTrace(await expected.Content.ReadAsStringAsync());
        var actualBody = TenantRoutes.WithoutTrace(await actual.Content.ReadAsStringAsync());
        if (expected.StatusCode != HttpStatusCode.NotFound || actual.StatusCode != HttpStatusCode.NotFound)
        {
            found.Add($"{route}: {(int)actual.StatusCode}, an unknown id gets {(int)expected.StatusCode}");
        }
        else if (expectedBody != actualBody)
        {
            found.Add($"{route}: the body differs from an unknown id's: {actualBody} / {expectedBody}");
        }

        return found;
    }

    // One hash per table of everything the tenant has in it: any change, audit rows included, changes it.
    private async Task<string> SnapshotAsync(string tenantId)
    {
        await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"));
        await connection.OpenAsync();
        var tables = new List<string>();
        await using var list = new NpgsqlCommand("SELECT table_name FROM information_schema.columns WHERE table_schema = 'hr' AND column_name = 'tenant_id' ORDER BY 1", connection);
        await using (var reader = await list.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        var parts = new List<string>();
        foreach (var table in tables)
        {
            await using var command = new NpgsqlCommand($"SELECT coalesce(md5(string_agg(t::text, ',' ORDER BY t::text)), '') FROM hr.{table} t WHERE tenant_id = @t", connection);
            command.Parameters.AddWithValue("t", tenantId);
            parts.Add($"{table}:{await command.ExecuteScalarAsync()}");
        }

        return string.Join('|', parts);
    }
}
