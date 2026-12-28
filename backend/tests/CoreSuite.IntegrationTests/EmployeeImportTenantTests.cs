using CoreSuite.Modules.Hr.Features.Employees.Import;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeImportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An import sees and changes only its own company.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeImportTenantTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-54.30")]
    public async Task The_same_emails_names_and_sites_of_another_company_do_not_count()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var tenant = await factory.CreateTenantAsync(Unique("Import"));
        using var other = await factory.SignInAsync(await factory.CreateAdminAsync(tenant), tenant);
        var employee = new ImportPerson { Site = Unique("Shared") };
        await ImportOkAsync(admin, Book(employee));
        var candidate = new ImportPerson();
        await CandidatesApiTests.CreateAsync(admin, email: candidate.Email!);

        var preview = await PreviewOkAsync(other, Book(employee, candidate));
        var result = await ImportOkAsync(other, Book(employee, candidate));

        Assert.All(preview.Rows, row =>
        {
            Assert.Equal(ImportOutcome.Import, row.Outcome);
            Assert.Empty(row.Problems);
        });
        Assert.Equal([employee.Site!], result.SitesCreated);
        using (TenantScopeKit.Working(tenant))
        {
            var theirs = await factory.ImportedAsync(employee);
            var site = await factory.QueryAsync(db => db.Sites.AsNoTracking().SingleAsync(row => row.Name == employee.Site));
            Assert.Equal(site.Id, Assert.Single(await factory.AssignmentsOfAsync(theirs.Id)).SiteId);
        }

        Assert.Equal(1, await factory.EmployeesWithNameAsync(employee.Name));
        Assert.Equal(0, await factory.EmployeesWithNameAsync(candidate.Name));
        Assert.Equal(1, await factory.QueryAsync(db => db.Sites.CountAsync(row => row.Name == employee.Site)));
        Assert.NotEqual(DefaultTenant.Id, tenant);
    }
}
