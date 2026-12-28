using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeImportKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the preview showed has changed meanwhile: nothing is saved and the answer is 409 (AC-54.22).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce), Trait("AC", "AC-54.22")]
public class EmployeeImportStaleTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    public static TheoryData<string> Changes => new("person", "candidate", "site", "name", "file");

    // "person" also makes the file's own row a skip and "candidate" an error: 409 comes before the row errors (AC-54.20).
    [Theory]
    [MemberData(nameof(Changes))]
    public async Task A_change_after_the_preview_is_409_and_saves_nothing(string change)
    {
        using var admin = await AdminAsync();
        var site = await admin.NewSiteAsync();
        var mine = new ImportPerson { Site = site.Name };
        var second = new ImportPerson();
        var file = Book(mine, second);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;
        switch (change)
        {
            case "person":
                await ImportOkAsync(admin, Book(new ImportPerson { Email = mine.Email }));
                break;
            case "candidate":
                await CandidatesApiTests.CreateAsync(admin, email: mine.Email!);
                break;
            case "site":
                (await SetActiveAsync(admin, site.Id, isActive: false)).EnsureSuccessStatusCode();
                break;
            case "name":
                await ImportOkAsync(admin, Book(new ImportPerson { Name = second.Name }));
                break;
            default:
                file = Book(mine, second with { Position = "Driver" });
                break;
        }

        using var response = await PostImportAsync(admin, file, hash);

        await AssertChangedAsync(response);
        Assert.Equal(0, await factory.QueryAsync(db => db.Employees.CountAsync(employee => employee.FullName == mine.Name)));
    }

    [Fact]
    public async Task Sending_the_import_twice_creates_each_person_once()
    {
        using var admin = await AdminAsync();
        var person = new ImportPerson { Site = Unique("Twice") };
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;

        using var first = await PostImportAsync(admin, file, hash);
        using var second = await PostImportAsync(admin, file, hash);

        first.EnsureSuccessStatusCode();
        await AssertChangedAsync(second);
        Assert.Equal(1, await factory.EmployeesWithNameAsync(person.Name));
        Assert.Equal(1, await factory.QueryAsync(db => db.Sites.CountAsync(site => site.Name == person.Site)));
    }
}
