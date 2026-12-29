using System.Diagnostics;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees.ListEmployeeIds;
using Xunit.Abstractions;
using static CoreSuite.IntegrationTests.BulkKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>200 existing and 500 imported people (AC-53.21).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance), Trait("AC", "AC-53.21")]
public class BulkSpeedTests(ApiFactory factory, ITestOutputHelper output)
{
    private const int Repeats = 3;

    [Fact]
    public async Task Every_request_answers_in_time_with_a_constant_number_of_statements()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        await factory.PeopleAsync([.. Enumerable.Range(0, 200).Select(index => new Person($"Existing {index:D3}"))]);
        // Every action changes its people, so each repeat takes fresh ones.
        List<Guid[]> imported = [];
        for (var repeat = 0; repeat < Repeats; repeat++)
        {
            imported.Add(await ImportedAsync(500));
        }

        var warmUp = await factory.PeopleAsync([.. Enumerable.Range(0, 5).Select(index => new Person($"Warm {index}"))]);
        var small = await factory.PeopleAsync([.. Enumerable.Range(0, 5).Select(index => new Person($"Small {index}"))]);
        await MeasureAsync(company, warmUp, "warm-up");

        var few = await MeasureAsync(company, small, "5");
        List<List<(string Name, int Statements, TimeSpan Time)>> many = [];
        foreach (var (people, repeat) in imported.Select((people, repeat) => (people, repeat)))
        {
            many.Add(await MeasureAsync(company, people, $"500 #{repeat + 1}"));
        }

        Assert.All(many, run => Assert.Equal(few.Select(step => step.Statements), run.Select(step => step.Statements)));
        foreach (var (step, index) in few.Select((step, index) => (step, index)))
        {
            var median = many.Select(run => run[index].Time).Order().ElementAt(Repeats / 2);
            output.WriteLine($"SPEED median {step.Name}: {median.TotalMilliseconds:F0} ms");
            Assert.True(median < TimeSpan.FromSeconds(1), $"{step.Name} took {median}.");
        }

        for (var warm = 0; warm < 2; warm++)
        {
            await company.Admin.GetStringAsync(IdsUrl);
        }

        List<TimeSpan> times = [];
        EmployeeSelection? selection = null;
        for (var repeat = 0; repeat < 7; repeat++)
        {
            var watch = Stopwatch.StartNew();
            selection = await company.Admin.GetFromJsonAsync<EmployeeSelection>(IdsUrl);
            times.Add(watch.Elapsed);
        }

        var typical = times.Order().ElementAt(times.Count / 2);
        output.WriteLine($"SPEED median ids: {typical.TotalMilliseconds:F0} ms");
        Assert.Equal((500, 200 + (Repeats * 500) + 10), (selection!.Ids.Length, selection.TotalCount));
        Assert.True(typical < TimeSpan.FromMilliseconds(300), $"Selecting everyone took {typical}.");
    }

    private Task<Guid[]> ImportedAsync(int count) => factory.QueryAsync(async db =>
    {
        var today = NzToday();
        var people = Enumerable.Range(0, count).Select(index => Employee.Import(
            $"Imported {index:D4}", $"bulk-{Guid.NewGuid():N}@example.com", "Cook",
            new EmployeeProfile(null, null, null, null, null, null, new DateOnly(2025, 1, 1)), today)).ToList();
        db.Employees.AddRange(people);
        await db.SaveChangesAsync();
        return people.Select(person => person.Id).ToArray();
    });

    private async Task<List<(string Name, int Statements, TimeSpan Time)>> MeasureAsync(BulkCompany company, Guid[] ids, string label)
    {
        var site = (await company.Admin.NewSiteAsync()).Id;
        var document = (await CreateHsOkAsync(company.Admin, $"Speed {label}")).Id;
        // Each action leaves a waiting email behind, so the links go first.
        (string Name, string Url, Func<bool, object> Body)[] actions =
        [
            ("links", LinksUrl, check => LinksBody(ids, check)),
            ("site", SiteUrl, check => SiteBody(ids, site, check)),
            ("documents", DocumentsUrl, check => DocumentsBody(ids, [document], check)),
        ];
        var steps = new List<(string, int, TimeSpan)>();
        foreach (var (name, url, body) in actions)
        {
            foreach (var validateOnly in new[] { true, false })
            {
                var before = factory.Statements.Count;
                var watch = Stopwatch.StartNew();
                var result = await company.Admin.BulkOkAsync(url, body(validateOnly));
                watch.Stop();
                Assert.Equal(ids.Length, result.DoneCount);
                var step = $"{name}{(validateOnly ? " check" : "")}";
                steps.Add((step, factory.Statements.Count - before, watch.Elapsed));
                output.WriteLine($"SPEED {label} {step}: {watch.ElapsedMilliseconds} ms, {factory.Statements.Count - before} statements");
            }
        }

        return steps;
    }
}
