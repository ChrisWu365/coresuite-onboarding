using System.Net;
using CoreSuite.Modules.Hr.Features.Search;
using CoreSuite.SharedKernel;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 59: each area of the search needs its own permission and stays inside its company.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SearchAreaTests(ApiFactory factory)
{
    private static readonly PermissionKey[] Areas =
    [
        PermissionKey.EmployeesRead, PermissionKey.CandidatesRead, PermissionKey.SitesRead, PermissionKey.HsRead,
        PermissionKey.ContractTemplatesRead,
    ];

    private static (int Current, int Past)?[] NumbersOf(SearchResponse found) =>
    [
        found.Employees is null ? null : found.Employees.Numbers(),
        found.Candidates is null ? null : found.Candidates.Numbers(),
        found.Sites is null ? null : found.Sites.Numbers(),
        found.HsDocuments is null ? null : found.HsDocuments.Numbers(),
        found.ContractTemplates is null ? null : found.ContractTemplates.Numbers(),
    ];

    private static async Task<SearchResponse> WithoutAsync(HttpClient client, string text, params PermissionKey[] without)
    {
        using var response = await client.GetWithoutAsync(SearchKit.UrlFor(text), without);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<SearchResponse>(response.Content))!;
    }

    [Fact]
    [Trait("AC", "AC-59.1")]
    public async Task An_area_without_its_permission_is_absent_and_the_others_answer()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        var marker = await factory.SeedEveryAreaAsync(tenant, client);
        (int, int)? one = (1, 0);
        // The candidate list also counts the employee's own, finished, candidate.
        (int, int)?[] held = [one, (1, 1), one, one, one];

        Assert.Equal(held, NumbersOf(await client.SearchAsync(marker)));
        for (var missing = 0; missing < Areas.Length; missing++)
        {
            var expected = Areas.Select((_, index) => index == missing ? null : held[index]).ToArray();
            Assert.Equal(expected, NumbersOf(await WithoutAsync(client, marker, Areas[missing])));
        }

        Assert.Equal(new SearchResponse(null, null, null, null, null), await WithoutAsync(client, marker, Areas));
    }

    [Fact]
    [Trait("AC", "AC-59.11")]
    public async Task One_statement_is_sent_per_held_area_and_none_for_an_area_not_held()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        var marker = await factory.SeedEveryAreaAsync(tenant, client);
        string[] tables = ["hr.employees", "hr.candidates", "hr.sites", "hr.hs_documents", "hr.contract_templates"];

        async Task<List<string>> StatementsAsync(params PermissionKey[] without)
        {
            factory.Statements.Texts = new();
            try
            {
                await WithoutAsync(client, marker, without);
                return [.. factory.Statements.Texts];
            }
            finally
            {
                factory.Statements.Texts = null;
            }
        }

        var all = await StatementsAsync();
        Assert.Equal(tables.Length, all.Count);
        // The search text travels as a parameter only.
        Assert.DoesNotContain(all, text => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
        for (var missing = 0; missing < Areas.Length; missing++)
        {
            var statements = await StatementsAsync(Areas[missing]);
            Assert.Equal(tables.Length - 1, statements.Count);
            Assert.DoesNotContain(statements, text => text.Contains(tables[missing], StringComparison.Ordinal));
        }

        Assert.Empty(await StatementsAsync(Areas));
    }

    [Fact]
    [Trait("AC", "AC-59.4")]
    public async Task No_session_is_refused_and_another_companys_records_are_never_found()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        var marker = await factory.SeedEveryAreaAsync(tenant, client);
        var (_, stranger) = await factory.NewListTenantAsync();
        using var anonymous = factory.CreateClient();

        using var refused = await anonymous.GetAsync(SearchKit.UrlFor(marker));

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        (int, int)? none = (0, 0);
        Assert.Equal([none, none, none, none, none], NumbersOf(await stranger.SearchAsync(marker)));
    }
}
