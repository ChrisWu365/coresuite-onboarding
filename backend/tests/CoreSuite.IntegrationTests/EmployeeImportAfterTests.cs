using System.Net;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using static CoreSuite.IntegrationTests.EmployeeImportKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.SensitiveViewKit;

namespace CoreSuite.IntegrationTests;

/// <summary>From the import on, an imported employee works like any other.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeImportAfterTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<Employee> NewImportedAsync(HttpClient admin)
    {
        var person = new ImportPerson();
        await ImportOkAsync(admin, Book(person));
        return await factory.ImportedAsync(person);
    }

    private static async Task<SensitiveViewPage> LogAsync(HttpClient admin, Guid id)
    {
        using var response = await admin.GetAsync(EmployeeLog(id));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return System.Text.Json.JsonSerializer.Deserialize<SensitiveViewPage>(await response.Content.ReadAsStringAsync(), Json)!;
    }

    [Fact]
    [Trait("AC", "AC-54.29")]
    public async Task Who_viewed_shows_the_entries_of_this_employee_only_and_works_when_there_are_none()
    {
        using var admin = await AdminAsync();
        var colleague = await NewImportedAsync(admin);
        var imported = await NewImportedAsync(admin);
        var body = new ShowEmployeePersonalDetailsRequest(EmployeePersonalPart.PersonalDetails, EmployeeViewPurpose.EditProfile);
        (await admin.PostAsync(EmployeePersonal(colleague.Id), body)).EnsureSuccessStatusCode();

        var empty = await LogAsync(admin, imported.Id);
        (await admin.PostAsync(EmployeePersonal(imported.Id), body)).EnsureSuccessStatusCode();
        var own = await LogAsync(admin, imported.Id);

        Assert.Empty(empty.Items);
        Assert.Single(own.Items);
    }

    [Fact]
    [Trait("AC", "AC-54.28")]
    public async Task Edit_sites_contracts_HS_offboarding_and_a_later_rehire_work()
    {
        using var admin = await AdminAsync();
        var employee = await NewImportedAsync(admin);

        var update = ValidUpdate();
        update["startDate"] = "2024-05-13";
        using var edited = await PutAsync(admin, employee.Id, update);
        var site = await admin.NewSiteAsync();
        await EmployeeSiteKit.AssignOkAsync(admin, employee.Id, site.Id);
        await ContractKit.CreateContractOkAsync(admin, employee.Id);
        var document = await HsDocumentKit.CreateHsOkAsync(admin);
        var assigned = await HsDocumentKit.AssignHsOkAsync(admin, document.Id, employee.Id);
        var link = await HsPortalKit.LinkTokenAsync(admin, employee.Id);
        using var anonymous = factory.CreateClient();
        var portal = await HsPortalKit.GetPortalOkAsync(anonymous, link);
        await factory.DrainOutboxAsync();
        await EmployeeOffboardingKit.StartOffboardingOkAsync(admin, employee.Id);
        var left = await EmployeeOffboardingKit.CompleteOffboardingOkAsync(admin, employee.Id);
        var (again, _, _) = await factory.ActivateWorkerAsync(admin, (string)update["email"]!);

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.NotNull(assigned);
        Assert.NotNull(portal);
        Assert.Equal(LifecycleStatus.Inactive, left.LifecycleStatus);
        Assert.Equal(employee.Id, (await factory.EmployeeAsync(again.Id)).PreviousEmployeeId);
    }
}
