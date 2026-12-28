using System.Text.Json;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 52: pages, search and order of the employee list, and the choices of the dialogs.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeListTests(ApiFactory factory)
{
    private async Task<(string Tenant, HttpClient Client, List<Employee> People)> SeedAsync(params Person[] people)
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        var seeded = await factory.InTenantAsync(tenant, db => PagedListSeed.AddPeopleAsync(db, people));
        return (tenant, client, seeded);
    }

    private static string[] Names(IEnumerable<EmployeeSummary> rows) => [.. rows.Select(row => row.FullName)];

    private static string Query(string text) => $"?search={Uri.EscapeDataString(text)}";

    [Fact]
    [Trait("AC", "AC-52.1")]
    [Trait("AC", "AC-52.3")]
    [Trait("AC", "AC-52.8")]
    public async Task Pages_of_50_hold_every_employee_once_also_when_all_were_created_at_the_same_instant()
    {
        var (tenant, client, people) = await SeedAsync(
            [.. Enumerable.Range(0, 55).Select(_ => new Person("Same Name", LifecycleStatus.OnboardingInProgress))]);
        var instant = DateTimeOffset.UtcNow.AddDays(-1);
        await factory.InTenantAsync(tenant, db => db.Employees.ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, instant)));

        foreach (var sort in new[] { "Newest", "Name", "StartDate" })
        {
            var first = await client.EmployeePageAsync($"?sort={sort}");
            var second = await client.EmployeePageAsync($"?sort={sort}&page=2");
            Assert.Equal((50, 55, 1, 50), (first.Items.Count, first.TotalCount, first.Page, first.PageSize));
            Assert.Equal((5, 55, 2), (second.Items.Count, second.TotalCount, second.Page));
            var expected = sort == "Name" ? people.Select(row => row.Id).Order() : people.Select(row => row.Id).OrderDescending();
            Assert.Equal(expected, first.Items.Concat(second.Items).Select(row => row.Id));
        }

        var past = await client.EmployeePageAsync("?page=3");
        Assert.Equal((0, 55, 3, 55), (past.Items.Count, past.TotalCount, past.Page, past.Counts.Current));
    }

    [Fact]
    [Trait("AC", "AC-52.4")]
    [Trait("AC", "AC-52.6")]
    public async Task Search_matches_a_part_of_name_or_position_ignoring_case_with_pattern_characters_taken_literally()
    {
        var (_, client, _) = await SeedAsync(
            new("Hēmi Ngata"), new("Aroha Smith", Position: "Forklift Driver"), new("Ten % Off"), new("Under_score"),
            new(@"Back\slash"), new("Plain Person", LifecycleStatus.Inactive, "Ārea Lead"));

        async Task Finds(string text, params string[] names) =>
            Assert.Equal(names.Order(), Names(await client.AllEmployeesAsync(Query(text))).Order());

        await Finds("ngat", "Hēmi Ngata");
        await Finds("  NGATA  ", "Hēmi Ngata");
        await Finds("HĒMI", "Hēmi Ngata");
        await Finds("Hemi");
        await Finds("ārea", "Plain Person");
        await Finds("forklift dri", "Aroha Smith");
        await Finds("%", "Ten % Off");
        await Finds("_", "Under_score");
        await Finds(@"\", @"Back\slash");
        await Finds("   ", "Hēmi Ngata", "Aroha Smith", "Ten % Off", "Under_score", @"Back\slash", "Plain Person");
        Assert.Empty(await client.AllEmployeesAsync(Query("nobody at all") + "&currentOnly=true"));
    }

    [Fact]
    [Trait("AC", "AC-52.5")]
    public async Task A_whole_email_address_finds_the_person_and_a_part_of_one_finds_nobody()
    {
        var email = $"quietkiwi-{Guid.NewGuid():N}@example.com";
        var (_, client, _) = await SeedAsync(new("Mail Person", Email: email), new("Other Person"));

        Assert.Equal(["Mail Person"], Names(await client.AllEmployeesAsync(Query($"  {email.ToUpperInvariant()} "))));
        Assert.Empty(await client.AllEmployeesAsync(Query(email[..^4])));
        Assert.Empty(await client.AllEmployeesAsync(Query("quietkiwi")));
        Assert.Empty(await client.AllEmployeesAsync(Query("@example.com")));
    }

    [Fact]
    [Trait("AC", "AC-52.8")]
    [Trait("AC", "AC-02.8")]
    public async Task The_orders_are_newest_by_default_name_with_macrons_beside_plain_letters_and_latest_start_first()
    {
        var day = new DateOnly(2025, 6, 1);
        var (tenant, client, people) = await SeedAsync(
            new("bravo", StartDate: day), new("Āwhina", StartDate: day.AddDays(9)), new("alpha"),
            new("Awa", StartDate: day.AddDays(1)), new("Charlie", StartDate: day.AddDays(-30)));
        // Created in the order written above; one save gives them all the same instant.
        foreach (var (person, index) in people.Select((person, index) => (person, index)))
        {
            var created = DateTimeOffset.UtcNow.AddDays(-10).AddMinutes(index);
            await factory.InTenantAsync(tenant, db => db.Employees.Where(row => row.Id == person.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, created)));
        }

        Assert.Equal(["Charlie", "Awa", "alpha", "Āwhina", "bravo"], Names(await client.AllEmployeesAsync()));
        Assert.Equal(["Charlie", "Awa", "alpha", "Āwhina", "bravo"], Names(await client.AllEmployeesAsync("?sort=newest")));
        Assert.Equal(["alpha", "Awa", "Āwhina", "bravo", "Charlie"], Names(await client.AllEmployeesAsync("?sort=Name")));
        Assert.Equal(["Āwhina", "Awa", "bravo", "Charlie", "alpha"], Names(await client.AllEmployeesAsync("?sort=StartDate")));
    }

    [Fact]
    [Trait("AC", "AC-52.12")]
    [Trait("AC", "AC-52.13")]
    public async Task The_choices_are_every_current_employee_of_the_company_by_name_with_four_values_each()
    {
        var people = Enumerable.Range(0, 52).Select(index => new Person($"Worker {index:D2}", LifecycleStatus.OnboardingInProgress)).ToList();
        people.AddRange([new("Zed Active"), new("ānaru Leaving", LifecycleStatus.OffboardingInProgress), new("Gone", LifecycleStatus.Inactive)]);
        var (_, client, seeded) = await SeedAsync([.. people]);
        var (_, other) = await factory.NewListTenantAsync();

        var choices = await client.ReadAsync<List<EmployeeChoice>>(PagedListKit.Choices);

        Assert.Equal(["ānaru Leaving", .. Enumerable.Range(0, 52).Select(index => $"Worker {index:D2}"), "Zed Active"], choices.Select(row => row.FullName));
        var first = seeded.Single(row => row.FullName == "ānaru Leaving");
        Assert.Equal(new EmployeeChoice(first.Id, first.FullName, "Cook", LifecycleStatus.OffboardingInProgress), choices[0]);
        using var raw = JsonDocument.Parse(await client.GetStringAsync(PagedListKit.Choices));
        Assert.All(raw.RootElement.EnumerateArray(), row => Assert.Equal(
            ["id", "fullName", "positionTitle", "lifecycleStatus"], row.EnumerateObject().Select(value => value.Name)));
        Assert.Empty(await other.ReadAsync<List<EmployeeChoice>>(PagedListKit.Choices));
    }
}
