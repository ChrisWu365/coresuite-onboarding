using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.Modules.Hr.SensitiveViews;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 56: what the view log says when the "Right to work" form loads the stored date.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeRightToWorkViewLogTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static DateOnly Soon => EmployeeSiteKit.NzToday().AddDays(40);

    [Fact]
    [Trait("AC", "AC-56.5")]
    public async Task Loading_the_date_for_the_form_is_logged_as_editing_the_right_to_work()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();
        await admin.RecordAsync(employee.Id, "WorkVisa", Soon);

        using var response = await ShowAsync(admin, employee.Id, EmployeePersonalPart.RightToWork);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = Assert.Single(await ViewsAsync(employee.Id));
        Assert.Equal(("Right to work details", SensitiveViewPurpose.EditRightToWork), (entry.Item, entry.Purpose!.Value));
    }

    [Theory]
    [InlineData(EmployeePersonalPart.PersonalDetails)]
    [InlineData(EmployeePersonalPart.TaxAndBank)]
    [Trait("AC", "AC-56.22")]
    public async Task The_right_to_work_purpose_is_refused_for_another_part(EmployeePersonalPart part)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();

        using var response = await ShowAsync(admin, employee.Id, part);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["purpose"], await response.ErrorKeysAsync());
        Assert.Empty(await ViewsAsync(employee.Id));
    }

    private static Task<HttpResponseMessage> ShowAsync(HttpClient admin, Guid id, EmployeePersonalPart part) =>
        admin.PostAsJsonAsync($"{EmployeesUrl}/{id}/personal-details", new { part = part.ToString(), purpose = "EditRightToWork" });

    private Task<List<SensitiveView>> ViewsAsync(Guid id) =>
        factory.QueryAsync(db => db.SensitiveViews.AsNoTracking().Where(view => view.EmployeeId == id).ToListAsync());
}
