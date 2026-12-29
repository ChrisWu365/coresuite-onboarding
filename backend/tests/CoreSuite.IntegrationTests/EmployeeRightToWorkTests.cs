using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.RightToWorkKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 56: HR records and corrects an employee's right to work.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeRightToWorkTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static DateOnly Soon => EmployeeSiteKit.NzToday().AddDays(40);

    [Fact]
    [Trait("AC", "AC-56.1")]
    [Trait("AC", "AC-56.2")]
    [Trait("AC", "AC-56.14")]
    public async Task An_imported_employee_gets_a_right_to_work_and_the_answer_holds_no_full_date()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();

        using var response = await admin.PutRightToWorkAsync(employee.Id, "WorkVisa", Soon);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(Iso(Soon), body, StringComparison.Ordinal);
        var payroll = (await GetDetailAsync(admin, employee.Id)).Payroll!;
        Assert.Equal(
            (WorkRightsStatus.WorkVisa, Masked.Date(Soon), false, true),
            (payroll.WorkRightsStatus!.Value, payroll.VisaExpiryMasked, payroll.VisaExpired!.Value, payroll.VisaExpiresSoon!.Value));
    }

    [Fact]
    [Trait("AC", "AC-56.2")]
    public async Task It_works_for_an_inactive_employee_and_never_changes_the_candidate()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewInactiveEmployeeAsync(admin);
        var candidateId = (await factory.EmployeeAsync(employee.Id)).CandidateId!.Value;
        var before = await factory.CandidateAsync(candidateId);

        var detail = await admin.RecordAsync(employee.Id, "StudentVisa", Soon);

        Assert.Equal(LifecycleStatus.Inactive, detail.LifecycleStatus);
        Assert.Equal(WorkRightsStatus.StudentVisa, detail.Payroll!.WorkRightsStatus);
        var after = await factory.CandidateAsync(candidateId);
        Assert.Equal(
            (before.WorkRightsStatus, before.VisaExpiryDate, before.UpdatedAt), (after.WorkRightsStatus, after.VisaExpiryDate, after.UpdatedAt));
    }

    [Fact]
    [Trait("AC", "AC-56.2")]
    public async Task An_activated_candidate_no_longer_shows_the_visa_as_expired()
    {
        using var admin = await AdminAsync();
        var employee = await factory.QueryAsync(db => DashboardSeed.AddActiveEmployeeAsync(db, "Activated lapsed", EmployeeSiteKit.NzToday().AddDays(-9)));

        var candidate = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesApiTests.CandidatesUrl}/{employee.CandidateId}"))!;

        Assert.False(candidate.Onboarding.VisaExpired);
        Assert.True((await GetDetailAsync(admin, employee.Id)).Payroll!.VisaExpired);
    }

    [Theory]
    [InlineData(null, null, "workRightsStatus")]
    [InlineData("WorkVisa", null, "visaExpiryDate")]
    [InlineData("NzCitizen", 30, "visaExpiryDate")]
    [InlineData("WorkVisa", 4000, "visaExpiryDate")]
    [InlineData("StudentVisa", -4000, "visaExpiryDate")]
    [Trait("AC", "AC-56.3")]
    [Trait("AC", "AC-56.4")]
    public async Task A_bad_value_is_400_at_its_field_and_nothing_is_saved(string? status, int? days, string field)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();

        using var response = await admin.PutRightToWorkAsync(employee.Id, status, days is { } d ? EmployeeSiteKit.NzToday().AddDays(d) : null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([field], await response.ErrorKeysAsync());
        Assert.Null((await factory.EmployeeAsync(employee.Id)).WorkRightsStatus);
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-56.9")]
    public async Task A_request_without_the_version_is_400()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();

        using var response = await admin.PutAsJsonAsync(Url(employee.Id), new { workRightsStatus = "NzCitizen" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await factory.EmployeeAsync(employee.Id)).WorkRightsStatus);
    }

    [Fact]
    [Trait("AC", "AC-56.3")]
    [Trait("AC", "AC-56.7")]
    [Trait("AC", "AC-56.8")]
    public async Task The_history_names_the_changed_fields_only_and_the_columns_are_encrypted()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();

        await admin.RecordAsync(employee.Id, "WorkVisa", Soon);
        var raw = await factory.RawColumnAsync(employee.Id, "visa_expiry_date");
        var rawStatus = await factory.RawColumnAsync(employee.Id, "work_rights_status");
        await admin.RecordAsync(employee.Id, "WorkVisa", Soon.AddDays(1));
        var last = await admin.RecordAsync(employee.Id, "NzResident", null);

        Assert.NotNull(raw);
        Assert.DoesNotContain(Iso(Soon), raw, StringComparison.Ordinal);
        Assert.DoesNotContain("WorkVisa", rawStatus!, StringComparison.Ordinal);
        Assert.Null(await factory.RawColumnAsync(employee.Id, "visa_expiry_date"));
        Assert.Equal(
            [("RightToWorkUpdated", "Status, Visa expiry date"), ("RightToWorkUpdated", "Visa expiry date"), ("RightToWorkUpdated", "Status, Visa expiry date")],
            last.History.Select(entry => (entry.Action, entry.Reason!)));
        Assert.All(last.History, entry => Assert.NotEmpty(entry.Actor));
    }

    [Fact]
    [Trait("AC", "AC-56.7")]
    public async Task Saving_without_a_change_writes_nothing()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();
        var first = await admin.RecordAsync(employee.Id, "WorkVisa", Soon);

        var second = await admin.RecordAsync(employee.Id, "WorkVisa", Soon);

        Assert.Equal(first.Version, second.Version);
        Assert.Single(second.History);
    }

    [Fact]
    [Trait("AC", "AC-56.9")]
    public async Task A_save_made_from_a_stale_page_is_409_under_version()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();
        var opened = (await GetDetailAsync(admin, employee.Id)).Version;
        await admin.RecordAsync(employee.Id, "WorkVisa", Soon);

        using var response = await admin.PutRightToWorkAsync(employee.Id, "NzCitizen", null, opened);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(["version"], await response.ErrorKeysAsync());
        Assert.Contains("This employee was changed after you opened the page. Nothing was saved.", body, StringComparison.Ordinal);
        Assert.Equal(Soon, (await factory.EmployeeAsync(employee.Id)).VisaExpiryDate);
    }

    [Theory]
    [InlineData(PermissionKey.EmployeesManage)]
    [InlineData(PermissionKey.SensitiveDataRead)]
    [Trait("AC", "AC-56.6")]
    public async Task Without_either_permission_it_is_403_before_any_lookup(PermissionKey missing)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();

        foreach (var id in new[] { employee.Id, Guid.CreateVersion7() })
        {
            using var response = await admin.SendWithoutAsync(HttpMethod.Put, Url(id), [missing], Body("NzCitizen", null, 1));
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        Assert.Null((await factory.EmployeeAsync(employee.Id)).WorkRightsStatus);
    }

    [Fact]
    [Trait("AC", "AC-56.6")]
    public async Task An_unknown_employee_or_one_of_another_company_is_404()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();
        var tenant = await factory.CreateTenantAsync();
        using var other = await factory.SignInAsync(await factory.CreateMemberAsync(tenant, SystemRole.Owner), tenant);

        using var unknown = await admin.PutAsJsonAsync(Url(Guid.CreateVersion7()), Body("NzCitizen", null, 1));
        using var foreign = await other.PutAsJsonAsync(Url(employee.Id), Body("NzCitizen", null, 1));

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Null((await factory.EmployeeAsync(employee.Id)).WorkRightsStatus);
    }

    [Fact]
    [Trait("AC", "AC-56.2")]
    [Trait("AC", "AC-56.13")]
    [Trait("AC", "AC-56.17")]
    public async Task The_person_moves_between_the_lists_as_soon_as_the_change_is_saved()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewImportedAsync();
        async Task<bool> ListedAsync(string task) => (await admin.AllEmployeesAsync($"?task={task}")).Any(row => row.Id == employee.Id);
        Assert.True(await ListedAsync("RightToWorkMissing"));

        await admin.RecordAsync(employee.Id, "WorkVisa", Soon);
        Assert.False(await ListedAsync("RightToWorkMissing"));
        Assert.True(await ListedAsync("VisaExpiresSoon"));

        await admin.RecordAsync(employee.Id, "WorkVisa", Soon.AddDays(200));
        Assert.False(await ListedAsync("VisaExpiresSoon"));

        await admin.RecordAsync(employee.Id, "WorkVisa", Soon);
        await admin.RecordAsync(employee.Id, "NzResident", null);
        Assert.False(await ListedAsync("VisaExpiresSoon"));
    }
}
