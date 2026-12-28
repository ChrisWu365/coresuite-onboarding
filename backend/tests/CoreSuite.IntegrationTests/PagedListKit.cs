using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Reads the paged employee and candidate lists (slice 52).</summary>
internal static class PagedListKit
{
    public const string Employees = "/api/admin/employees";

    public const string Candidates = "/api/admin/candidates";

    public const string Choices = "/api/admin/employees/choices";

    public static async Task<T> ReadAsync<T>(this HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} answered {(int)response.StatusCode}.");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static Task<EmployeePage> EmployeePageAsync(this HttpClient client, string query = "") =>
        client.ReadAsync<EmployeePage>($"{Employees}{query}");

    public static Task<CandidatePage> CandidatePageAsync(this HttpClient client, string query = "") =>
        client.ReadAsync<CandidatePage>($"{Candidates}{query}");

    /// <summary>Every employee the query matches, by walking all pages; fails when a page or the total does not add up.</summary>
    public static Task<List<EmployeeSummary>> AllEmployeesAsync(this HttpClient client, string query = "") =>
        WalkAsync(query, row => row.Id, async paged =>
        {
            var page = await client.EmployeePageAsync(paged);
            return (page.Items, page.TotalCount, page.PageSize);
        });

    /// <summary>Every candidate the query matches, by walking all pages.</summary>
    public static Task<List<CandidateSummary>> AllCandidatesAsync(this HttpClient client, string query = "") =>
        WalkAsync(query, row => row.Id, async paged =>
        {
            var page = await client.CandidatePageAsync(paged);
            return (page.Items, page.TotalCount, page.PageSize);
        });

    private static async Task<List<T>> WalkAsync<T>(
        string query, Func<T, Guid> id, Func<string, Task<(IReadOnlyList<T> Items, int Total, int Size)>> read)
    {
        var all = new List<T>();
        for (var number = 1; ; number++)
        {
            var (items, total, size) = await read($"{query}{(query.Length == 0 ? '?' : '&')}page={number}");
            Assert.True(items.Count <= size);
            all.AddRange(items);
            if (items.Count == 0 || all.Count >= total)
            {
                Assert.Equal(total, all.Count);
                Assert.Equal(all.Count, all.Select(id).Distinct().Count());
                return all;
            }
        }
    }

    /// <summary>The field names of a 400 answer.</summary>
    public static async Task<string[]> RejectedFieldsAsync(this HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{url} answered {(int)response.StatusCode}.");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return [.. problem.RootElement.GetProperty("errors").EnumerateObject().Select(field => field.Name)];
    }

    /// <summary>A tenant of its own, so that counts and order are exact, and an owner signed in to it.</summary>
    public static async Task<(string Tenant, HttpClient Client)> NewListTenantAsync(this ApiFactory factory)
    {
        var tenant = await factory.CreateTenantAsync();
        return (tenant, await factory.SignInAsync(await factory.CreateMemberAsync(tenant, SystemRole.Owner), tenant));
    }

    public static async Task<T> InTenantAsync<T>(this ApiFactory factory, string tenant, Func<HrDbContext, Task<T>> act)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await act(scope.TenantDb(tenant));
    }
}
