using System.Diagnostics;
using Xunit.Abstractions;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 52: the lists of the largest expected company answer within the target.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class ListSpeedTests(ApiFactory factory, ITestOutputHelper output)
{
    private const int Repeats = 7;
    private static readonly TimeSpan Target = TimeSpan.FromMilliseconds(300);

    private sealed record Measured(string Name, double Milliseconds, int Statements, int Rows);

    private static List<(string Name, string Url)> Requests(ListSpeedKit.Company company)
    {
        var requests = new List<(string, string)>();
        void Employees(string query) => requests.Add(($"employees{query}", $"{PagedListKit.Employees}{query}"));
        void Candidates(string query) => requests.Add(($"candidates{query}", $"{PagedListKit.Candidates}{query}"));

        foreach (var query in new[]
        {
            "", "?currentOnly=true", "?lifecycleStatus=OnboardingInProgress", "?lifecycleStatus=Active",
            "?lifecycleStatus=OffboardingInProgress", "?lifecycleStatus=Inactive", "?sort=Name", "?sort=StartDate",
            "?search=work", "?task=VisaExpired", "?task=VisaExpiresSoon", "?task=RightToWorkMissing", "?task=LastDayPassed", "?task=ContractsAwaitingSignature", "?task=HsOutstanding",
            "?withoutSite=true",
        })
        {
            Employees(query);
        }

        requests.Add(("employees?search=<email>", $"{PagedListKit.Employees}?search={Uri.EscapeDataString(company.Email)}"));
        requests.Add(("employees?siteId=<site>", $"{PagedListKit.Employees}?siteId={company.SiteId}"));
        foreach (var query in new[]
        {
            "", "?tab=InProgress", "?tab=NeedsYou", "?tab=WaitingOnCandidate", "?tab=Finished", "?status=Invited", "?linkExpired=true",
            "?search=applicant", "?sort=Oldest", "?sort=Name",
        })
        {
            Candidates(query);
        }

        requests.Add(("candidates?search=<email>", $"{PagedListKit.Candidates}?search={Uri.EscapeDataString(company.Email)}"));
        requests.Add(("choices", PagedListKit.Choices));
        return requests;
    }

    private async Task<Measured> MeasureAsync(HttpClient client, string name, string url)
    {
        for (var warmUp = 0; warmUp < 2; warmUp++)
        {
            await client.GetStringAsync(url);
        }

        var times = new List<double>();
        var before = factory.Statements.Count;
        var body = string.Empty;
        for (var repeat = 0; repeat < Repeats; repeat++)
        {
            var watch = Stopwatch.StartNew();
            body = await client.GetStringAsync(url);
            times.Add(watch.Elapsed.TotalMilliseconds);
        }

        var statements = (factory.Statements.Count - before) / Repeats;
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var rows = json.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array
            ? json.RootElement.GetArrayLength()
            : json.RootElement.GetProperty("items").GetArrayLength();
        return new Measured(name, times.Order().ElementAt(Repeats / 2), statements, rows);
    }

    private async Task<List<Measured>> MeasureAllAsync(HttpClient client, ListSpeedKit.Company company)
    {
        var requests = Requests(company);
        var lastEmployees = ((await client.EmployeePageAsync()).TotalCount + 49) / 50;
        var lastCandidates = ((await client.CandidatePageAsync()).TotalCount + 49) / 50;
        requests.Add(("employees last page", $"{PagedListKit.Employees}?page={lastEmployees}&sort=Name"));
        requests.Add(("candidates last page", $"{PagedListKit.Candidates}?page={lastCandidates}&sort=Name"));

        var measured = new List<Measured>();
        foreach (var (name, url) in requests)
        {
            measured.Add(await MeasureAsync(client, name, url));
        }

        return measured;
    }

    [Fact]
    [Trait("AC", "AC-52.14")]
    [Trait("AC", "AC-56.19")]
    public async Task Every_list_request_of_a_large_company_answers_within_300_ms_with_no_more_statements_than_a_small_one()
    {
        var (smallTenant, small) = await factory.NewListTenantAsync();
        var smallCompany = await factory.SeedCompanyAsync(smallTenant, 8, 2, 7);
        var (tenant, client) = await factory.NewListTenantAsync();
        var company = await factory.SeedCompanyAsync(tenant, 200, 1800, 1000);

        var few = await MeasureAllAsync(small, smallCompany);
        var many = await MeasureAllAsync(client, company);

        foreach (var (row, other) in many.Zip(few))
        {
            output.WriteLine($"SPEED {row.Name}: {row.Milliseconds:F1} ms, {row.Statements} statements (small company {other.Statements}), {row.Rows} rows");
        }

        Assert.Equal((2000, 3000), ((await client.EmployeePageAsync()).TotalCount, (await client.CandidatePageAsync()).TotalCount));
        Assert.All(many, row => Assert.True(row.Milliseconds < Target.TotalMilliseconds, $"{row.Name} took {row.Milliseconds:F0} ms."));
        Assert.All(many.Where(row => row.Name != "choices"), row => Assert.InRange(row.Rows, 1, 50));
        Assert.Equal(200, many.Single(row => row.Name == "choices").Rows);
        Assert.Equal(few.Select(row => (row.Name, row.Statements)), many.Select(row => (row.Name, row.Statements)));
    }

    [Fact]
    [Trait("AC", "AC-55.23")]
    public async Task The_lists_of_a_limited_member_of_a_large_company_answer_within_300_ms()
    {
        var (tenant, owner) = await factory.NewListTenantAsync();
        var company = await factory.SeedCompanyAsync(tenant, 200, 1800, 1000);
        var supervisor = await factory.CreateMemberAsync(tenant, CoreSuite.Modules.Identity.Tenants.SystemRole.Admin);
        var client = await factory.SignInAsync(supervisor, tenant);
        await factory.WriteLimitAsync(tenant, supervisor.Id, true, [company.SiteId]);
        string[] open =
        [
            "", "?currentOnly=true", "?lifecycleStatus=Active", "?sort=Name", "?sort=StartDate", "?search=work",
            "?task=HsOutstanding", "?withoutSite=true", $"?siteId={company.SiteId}",
        ];
        List<(string Name, string Url)> requests =
            [.. open.Select(query => ($"limited employees{query}", $"{PagedListKit.Employees}{query}")), ("limited choices", PagedListKit.Choices)];

        foreach (var (name, url) in requests)
        {
            var row = await MeasureAsync(client, name, url);
            output.WriteLine($"SPEED {row.Name}: {row.Milliseconds:F1} ms, {row.Statements} statements, {row.Rows} rows");
            Assert.True(row.Milliseconds < Target.TotalMilliseconds, $"{row.Name} took {row.Milliseconds:F0} ms.");
        }

        Assert.InRange((await client.EmployeePageAsync()).TotalCount, 1, 200);
        Assert.Equal(2000, (await owner.EmployeePageAsync()).TotalCount);
        await ExplainAsync(tenant, company.SiteId);
    }

    // The plans of the list's page and of a count, without and with a limit, as the application's role sees them.
    private async Task ExplainAsync(string tenant, Guid siteId)
    {
        await using var connection = await factory.OpenAppAsync(tenant);
        foreach (var access in new[] { "all", "sites" })
        {
            await RowSecurityKit.ExecuteAsync(connection,
                "SELECT set_config('app.site_access', @access, false), set_config('app.site_ids', @ids, false)",
                ("access", access), ("ids", $"{{{siteId}}}"));
            foreach (var query in new[] { "SELECT *", "SELECT count(*)" })
            {
                var page = query == "SELECT *" ? " ORDER BY created_at DESC, id DESC LIMIT 50" : string.Empty;
                await using var command = new Npgsql.NpgsqlCommand(
                    $"EXPLAIN (ANALYZE, BUFFERS) {query} FROM hr.employees WHERE tenant_id = @tenant{page}", connection);
                command.Parameters.AddWithValue("tenant", tenant);
                await using var reader = await command.ExecuteReaderAsync();
                output.WriteLine($"PLAN {access} {query}");
                while (await reader.ReadAsync())
                {
                    output.WriteLine($"PLAN   {reader.GetString(0)}");
                }
            }
        }
    }
}
