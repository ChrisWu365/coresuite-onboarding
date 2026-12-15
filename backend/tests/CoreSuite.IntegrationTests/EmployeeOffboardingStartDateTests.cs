using System.Globalization;
using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An offboarding date cannot lie before a start date that has been reached.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeOffboardingStartDateTests(ApiFactory factory)
{
    private async Task<Guid> EmployeeStartingAsync(HttpClient admin, string? startDate)
    {
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var body = ValidUpdate();
        body["email"] = (await factory.EmployeeAsync(employee.Id)).Email;
        body["startDate"] = startDate;
        using var update = await PutAsync(admin, employee.Id, body);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        return employee.Id;
    }

    [Fact]
    [Trait("AC", "AC-26.16")]
    [Trait("AC", "AC-27.1")]
    public async Task A_date_before_a_start_date_already_reached_returns_400_and_changes_nothing_and_the_start_date_itself_is_allowed()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var id = await EmployeeStartingAsync(admin, "2025-06-01");

        using var refused = await StartOffboardingAsync(admin, id, new { offboardingDate = "2025-05-31" });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.NotNull(await ErrorAsync(refused, "offboardingDate"));
        Assert.Equal(LifecycleStatus.Active, (await factory.EmployeeAsync(id)).LifecycleStatus);
        Assert.Empty(await factory.AuditOfAsync(id, EmployeeAuditActions.OffboardingStarted));
        var accepted = await StartOffboardingOkAsync(admin, id, new { offboardingDate = "2025-06-01" });
        Assert.Equal(new DateOnly(2025, 6, 1), accepted.OffboardingDate);
    }

    [Fact]
    [Trait("AC", "AC-26.17")]
    public async Task A_start_date_after_today_or_no_start_date_accepts_any_offboarding_date()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var withdrawing = await EmployeeStartingAsync(admin, NzToday().AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var undated = await EmployeeStartingAsync(admin, null);

        var first = await StartOffboardingOkAsync(admin, withdrawing, new { offboardingDate = "2020-01-01" });
        var second = await StartOffboardingOkAsync(admin, undated, new { offboardingDate = "2020-01-01" });

        Assert.Equal(new DateOnly(2020, 1, 1), first.OffboardingDate);
        Assert.Equal(new DateOnly(2020, 1, 1), second.OffboardingDate);
    }
}
