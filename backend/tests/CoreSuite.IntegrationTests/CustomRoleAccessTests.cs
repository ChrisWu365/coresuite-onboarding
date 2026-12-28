using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.RolesKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 35: what a real custom role opens in the HR module (includes, and the employee's email address).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class CustomRoleAccessTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<HttpClient> WithRoleAsync(HttpClient admin, params string[] permissions)
    {
        var role = await CreateRoleOkAsync(admin, permissions);
        return (await factory.MemberWithAsync(DefaultTenant.Id, role.Id)).Client;
    }

    [Theory]
    [Trait("AC", "AC-35.16")]
    [InlineData("contracts.read", true, true)]
    [InlineData("emails.read", true, true)]
    [InlineData("hs.manage", true, false)]
    [InlineData("sites.read", false, false)]
    public async Task A_role_of_an_area_that_names_people_reads_those_people(string permission, bool employees, bool candidates)
    {
        using var admin = await AdminAsync();
        using var client = await WithRoleAsync(admin, permission);

        using var employeeList = await client.GetAsync(EmployeesUrl);
        using var candidateList = await client.GetAsync(CandidatesApiTests.CandidatesUrl);

        Assert.Equal(employees ? HttpStatusCode.OK : HttpStatusCode.Forbidden, employeeList.StatusCode);
        Assert.Equal(candidates ? HttpStatusCode.OK : HttpStatusCode.Forbidden, candidateList.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-35.16")]
    public async Task The_dashboard_and_the_outbox_show_the_names_a_role_may_read_through_its_includes()
    {
        using var admin = await AdminAsync();
        var worker = await factory.NewEmployeeAsync(admin);
        await OutboxKit.SetEmailAsync(admin, worker.Id, $"outbox-{Guid.NewGuid():N}@example.com");
        using var queued = await admin.PostAsync(OutboxKit.EmailUrl(worker.Id), null);
        Assert.True(queued.IsSuccessStatusCode);
        using var client = await WithRoleAsync(admin, "emails.read");
        var name = (await factory.EmployeeAsync(worker.Id)).FullName;

        var activity = (await client.GetFromJsonAsync<List<ActivityItem>>("/api/admin/dashboard/activity"))!;
        using var outbox = await client.GetAsync("/api/admin/email-outbox");

        Assert.Contains(activity, item => item.EntityId == worker.Id && item.SubjectName == name);
        Assert.Equal(HttpStatusCode.OK, outbox.StatusCode);
        Assert.Contains(name, await outbox.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        await factory.DrainOutboxAsync();
    }

    [Theory]
    [Trait("AC", "AC-35.18")]
    [InlineData("sensitive_data.read")]
    [InlineData("pay.read")]
    [InlineData("health.read")]
    public async Task Changing_an_employees_email_needs_pay_and_sensitive_data_but_other_changes_and_case_do_not(string only)
    {
        using var admin = await AdminAsync();
        var worker = await factory.NewEmployeeAsync(admin);
        var email = (await factory.EmployeeAsync(worker.Id)).Email;
        using var client = await WithRoleAsync(admin, "employees.manage", only);
        var update = ValidUpdate();
        update["dateOfBirth"] = null;
        update["address"] = null;
        update["keepPersonalDetails"] = true;
        update["email"] = $"moved-{Guid.NewGuid():N}@example.com";

        using var moved = await PutAsync(client, worker.Id, update);

        Assert.Equal(HttpStatusCode.Forbidden, moved.StatusCode);
        Assert.Equal("permission_denied", await ProblemTestKit.ReasonOrNullAsync(moved));
        var unchanged = await factory.EmployeeAsync(worker.Id);
        Assert.Equal((email, worker.FullName), (unchanged.Email, unchanged.FullName));
        update["email"] = email.ToUpperInvariant();
        update["positionTitle"] = "Team lead";
        using var cased = await PutAsync(client, worker.Id, update);
        Assert.Equal(HttpStatusCode.OK, cased.StatusCode);
        Assert.Equal("Team lead", (await factory.EmployeeAsync(worker.Id)).PositionTitle);
    }

    [Fact]
    [Trait("AC", "AC-35.18")]
    public async Task With_both_permissions_the_email_of_an_employee_changes()
    {
        using var admin = await AdminAsync();
        var worker = await factory.NewEmployeeAsync(admin);
        using var client = await WithRoleAsync(admin, "employees.manage", "pay.read", "sensitive_data.read");

        await OutboxKit.SetEmailAsync(client, worker.Id, $"moved-{Guid.NewGuid():N}@example.com");
    }

    [Fact]
    [Trait("AC", "AC-35.17")]
    public async Task A_role_that_manages_candidates_with_all_three_details_can_invite()
    {
        using var admin = await AdminAsync();
        using var client = await WithRoleAsync(admin, "candidates.manage", "sensitive_data.read", "health.read", "pay.read");

        await CandidatesApiTests.CreateAsync(client);
    }
}
