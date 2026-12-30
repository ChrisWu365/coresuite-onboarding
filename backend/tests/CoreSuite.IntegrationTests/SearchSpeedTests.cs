using System.Diagnostics;
using CoreSuite.Modules.Identity.Tenants;
using Xunit.Abstractions;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 59: the search of the largest expected company answers within the target.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class SearchSpeedTests(ApiFactory factory, ITestOutputHelper output)
{
    private const int Repeats = 7;
    private static readonly TimeSpan Target = TimeSpan.FromMilliseconds(300);

    private sealed record Measured(string Name, double Milliseconds, int Statements);

    private async Task<List<Measured>> MeasureAsync(HttpClient client, string who, string email)
    {
        var measured = new List<Measured>();
        foreach (var (name, text) in new[] { ("common", "er"), ("rare", "Worker 0150"), ("email", email), ("none", "Nothing like it") })
        {
            var url = SearchKit.UrlFor(text);
            for (var warmUp = 0; warmUp < 2; warmUp++)
            {
                await client.GetStringAsync(url);
            }

            var times = new List<double>();
            var before = factory.Statements.Count;
            for (var repeat = 0; repeat < Repeats; repeat++)
            {
                var watch = Stopwatch.StartNew();
                await client.GetStringAsync(url);
                times.Add(watch.Elapsed.TotalMilliseconds);
            }

            measured.Add(new Measured($"{who} {name}", times.Order().ElementAt(Repeats / 2), (factory.Statements.Count - before) / Repeats));
        }

        return measured;
    }

    private async Task<HttpClient> LimitedAsync(string tenant, Guid siteId)
    {
        var supervisor = await factory.CreateMemberAsync(tenant, SystemRole.Admin);
        var client = await factory.SignInAsync(supervisor, tenant);
        await factory.WriteLimitAsync(tenant, supervisor.Id, true, [siteId]);
        return client;
    }

    [Fact]
    [Trait("AC", "AC-59.11")]
    public async Task Every_search_of_a_large_company_answers_within_300_ms_with_no_more_statements_than_a_small_one()
    {
        var (smallTenant, small) = await factory.NewListTenantAsync();
        var smallCompany = await factory.SeedCompanyAsync(smallTenant, 8, 2, 7);
        var (tenant, client) = await factory.NewListTenantAsync();
        var company = await factory.SeedCompanyAsync(tenant, 200, 1800, 3000 - 2000);

        List<Measured> few =
        [
            .. await MeasureAsync(small, "owner", smallCompany.Email),
            .. await MeasureAsync(await LimitedAsync(smallTenant, smallCompany.SiteId), "limited", smallCompany.Email),
        ];
        List<Measured> many =
        [
            .. await MeasureAsync(client, "owner", company.Email),
            .. await MeasureAsync(await LimitedAsync(tenant, company.SiteId), "limited", company.Email),
        ];

        foreach (var (row, other) in many.Zip(few))
        {
            output.WriteLine($"SPEED search {row.Name}: {row.Milliseconds:F1} ms, {row.Statements} statements (small company {other.Statements})");
        }

        var found = await client.SearchAsync("er");
        var candidates = (await client.CandidatePageAsync("?search=er")).Counts;
        Assert.Equal(1800, found.Employees!.Past);
        Assert.Equal((candidates.InProgress, candidates.Finished), found.Candidates.Numbers());
        Assert.Equal(3000, (await client.CandidatePageAsync()).TotalCount);
        Assert.All(many, row => Assert.True(row.Milliseconds < Target.TotalMilliseconds, $"{row.Name} took {row.Milliseconds:F0} ms."));
        Assert.Equal(few.Select(row => (row.Name, row.Statements)), many.Select(row => (row.Name, row.Statements)));
    }
}
