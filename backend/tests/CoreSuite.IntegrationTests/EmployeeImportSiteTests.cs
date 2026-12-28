using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Employees.Import;
using CoreSuite.Modules.Hr.Features.Sites;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeImportKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Which site a name means, which sites are created, and when the assignment starts.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeImportSiteTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task<Guid> SiteAsync(HttpClient admin, string name)
    {
        using var created = await admin.PostAsJsonAsync("/api/admin/sites", new { name, address = "" });
        created.EnsureSuccessStatusCode();
        return (await created.Content.ReadFromJsonAsync<SiteResponse>())!.Id;
    }

    private async Task<Guid> SiteOfAsync(ImportPerson person)
    {
        var employee = await factory.ImportedAsync(person);
        return Assert.Single(await factory.AssignmentsOfAsync(employee.Id)).SiteId;
    }

    [Fact]
    [Trait("AC", "AC-54.16")]
    public async Task A_name_matches_ignoring_case_and_spaces_and_the_exact_spelling_wins()
    {
        using var admin = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var spaced = await SiteAsync(admin, $"North   Yard {tag}");
        var single = await SiteAsync(admin, $"South Yard {tag}");
        await SiteAsync(admin, $"South  Yard {tag}");
        await SiteAsync(admin, $"East  Yard {tag}");
        await SiteAsync(admin, $"East   Yard {tag}");
        var north = new ImportPerson { Site = $"  north yard {tag.ToUpperInvariant()}" };
        var south = new ImportPerson { Site = $"SOUTH YARD {tag}" };

        var ambiguous = await PreviewOkAsync(admin, Book(new ImportPerson { Site = $"East Yard {tag}" }));
        var preview = await PreviewOkAsync(admin, Book(north, south));
        await ImportOkAsync(admin, Book(north, south));

        var problem = Assert.Single(Assert.Single(ambiguous.Rows).Problems);
        Assert.Equal((ImportColumn.SiteName, false), (problem.Column!.Value, problem.IsWarning));
        Assert.Empty(preview.NewSites);
        Assert.Equal(spaced, await SiteOfAsync(north));
        Assert.Equal(single, await SiteOfAsync(south));
    }

    [Fact]
    [Trait("AC", "AC-54.16"), Trait("AC", "AC-54.21")]
    public async Task A_new_name_is_one_new_site_in_the_first_rows_spelling()
    {
        using var admin = await AdminAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var people = new[]
        {
            new ImportPerson { Site = $"Harbour Yard {tag}" }, new ImportPerson { Site = $"harbour  yard {tag.ToUpperInvariant()}" },
            new ImportPerson { Site = $"Depot {tag}" },
        };

        var preview = await PreviewOkAsync(admin, Book(people));
        var result = await ImportOkAsync(admin, Book(people));

        Assert.Equal([new ImportNewSite($"Harbour Yard {tag}", 2), new ImportNewSite($"Depot {tag}", 1)], preview.NewSites);
        Assert.Equal([$"Harbour Yard {tag}", $"Depot {tag}"], result.SitesCreated);
        var site = Assert.Single(await factory.QueryAsync(db => db.Sites.AsNoTracking().Where(row => row.Name.Contains("Harbour") && row.Name.Contains(tag)).ToListAsync()));
        Assert.Equal(($"Harbour Yard {tag}", "", true), (site.Name, site.Address, site.IsActive));
        Assert.Equal(site.Id, await SiteOfAsync(people[0]));
        Assert.Equal(site.Id, await SiteOfAsync(people[1]));
    }

    [Fact]
    [Trait("AC", "AC-54.16")]
    public async Task A_deactivated_site_is_an_error()
    {
        using var admin = await AdminAsync();
        var closed = await admin.NewSiteAsync(active: false);

        var row = Assert.Single((await PreviewOkAsync(admin, Book(new ImportPerson { Site = closed.Name.ToUpperInvariant() }))).Rows);

        Assert.Equal(ImportOutcome.Error, row.Outcome);
        Assert.Equal((ImportColumn.SiteName, "This site is deactivated: activate it or choose another."), (row.Problems[0].Column!.Value, row.Problems[0].Message));
    }

    [Fact]
    [Trait("AC", "AC-54.17")]
    public async Task The_assignment_starts_on_the_site_start_date_or_today_and_is_optional()
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        var dated = new ImportPerson { Site = site.Name, SiteStart = "2025-02-01" };
        var undated = new ImportPerson { Site = site.Name };
        var nowhere = new ImportPerson();

        await ImportOkAsync(admin, Book(dated, undated, nowhere));

        async Task<List<DateOnly>> StartsAsync(ImportPerson person) =>
            [.. (await factory.AssignmentsOfAsync((await factory.ImportedAsync(person)).Id)).Select(row => row.StartDate)];
        Assert.Equal([new DateOnly(2025, 2, 1)], await StartsAsync(dated));
        Assert.Equal([NzToday()], await StartsAsync(undated));
        Assert.Empty(await StartsAsync(nowhere));
    }
}
