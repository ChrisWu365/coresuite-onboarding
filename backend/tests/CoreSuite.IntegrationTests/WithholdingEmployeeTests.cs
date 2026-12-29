using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features;
using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.DashboardSeed;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.WithholdingAsserts;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 40: the employee detail, the edit and the dashboard task leave out what the caller's role may not read.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class WithholdingEmployeeTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [MemberData(nameof(Access.AllNames), MemberType = typeof(Access))]
    [Trait("AC", "AC-31.11")]
    [Trait("AC", "AC-31.14")]
    [Trait("AC", "AC-31.24")]
    public async Task The_employee_detail_holds_only_what_each_permission_allows(string name)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);

        using var response = await admin.GetWithoutAsync($"{EmployeesUrl}/{worker.EmployeeId}", access.Without);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoFullValues(body, access);
        AssertEmployee(System.Text.Json.JsonSerializer.Deserialize<Modules.Hr.Features.Employees.EmployeeDetail>(body, System.Text.Json.JsonSerializerOptions.Web)!, access);
    }

    private static Dictionary<string, object?> Edit(Dictionary<string, object?> update, bool withPersonal)
    {
        if (!withPersonal)
        {
            update["dateOfBirth"] = null;
            update["address"] = null;
        }

        return update;
    }

    [Fact]
    [Trait("AC", "AC-31.19")]
    public async Task Without_sensitive_data_read_an_edit_that_leaves_the_fields_out_keeps_the_stored_values()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var before = await factory.EmployeeAsync(employee.Id);
        var update = ValidUpdate("Renamed Without Personal");
        // The stored address: changing it needs pay.read and sensitive_data.read since slice 35 (AC-35.18).
        update["email"] = before.Email;

        using var response = await admin.SendWithoutAsync(HttpMethod.Put, $"{EmployeesUrl}/{employee.Id}", Access.NoPersonal.Without, Edit(update, withPersonal: false));
        var body = await response.Content.ReadAsStringAsync();
        var detail = System.Text.Json.JsonSerializer.Deserialize<Modules.Hr.Features.Employees.EmployeeDetail>(body, System.Text.Json.JsonSerializerOptions.Web)!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoFullValues(body, Access.NoPersonal);
        Assert.Equal("Renamed Without Personal", detail.FullName);
        Assert.Equal("Sibling", detail.EmergencyContactRelationship);
        Assert.Equal([WithheldGroup.Personal], detail.Withheld);
        Assert.Null(detail.DateOfBirthMasked);
        Assert.Null(detail.AddressMasked);
        var after = await factory.EmployeeAsync(employee.Id);
        Assert.Equal("Renamed Without Personal", after.FullName);
        Assert.NotNull(before.DateOfBirth);
        Assert.Equal(before.DateOfBirth, after.DateOfBirth);
        Assert.NotNull(before.Address);
        Assert.Equal(before.Address, after.Address);
    }

    [Fact]
    [Trait("AC", "AC-31.19")]
    public async Task Keeping_the_personal_details_keeps_both_values_even_for_a_caller_who_may_read_them()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var before = await factory.EmployeeAsync(employee.Id);
        var update = Edit(ValidUpdate("Renamed Form Opened Without Access"), withPersonal: false);
        update["keepPersonalDetails"] = true;

        // The form was loaded without the permission and sent null; the permission was granted since. The stored values stay.
        using var response = await admin.PutAsJsonAsync($"{EmployeesUrl}/{employee.Id}", update);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await factory.EmployeeAsync(employee.Id);
        Assert.Equal("Renamed Form Opened Without Access", after.FullName);
        Assert.NotNull(before.DateOfBirth);
        Assert.Equal(before.DateOfBirth, after.DateOfBirth);
        Assert.NotNull(before.Address);
        Assert.Equal(before.Address, after.Address);
    }

    [Theory]
    [InlineData("dateOfBirth", "1988-03-04")]
    [InlineData("address", "2 King Street, Wellington")]
    [Trait("AC", "AC-31.19")]
    public async Task Keeping_the_personal_details_together_with_a_value_is_400(string field, string value)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var update = Edit(ValidUpdate(), withPersonal: false);
        update["keepPersonalDetails"] = true;
        update[field] = value;

        using var response = await admin.PutAsJsonAsync($"{EmployeesUrl}/{employee.Id}", update);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("keepPersonalDetails", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("dateOfBirth", "1988-03-04")]
    [InlineData("address", "2 King Street, Wellington")]
    [Trait("AC", "AC-31.19")]
    public async Task Without_sensitive_data_read_sending_a_withheld_field_is_403_and_changes_nothing(string field, string value)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var before = await factory.EmployeeAsync(employee.Id);
        var update = Edit(ValidUpdate("Must Not Be Saved"), withPersonal: false);
        update[field] = value;

        using var response = await admin.SendWithoutAsync(HttpMethod.Put, $"{EmployeesUrl}/{employee.Id}", Access.NoPersonal.Without, update);

        // The same body the middleware writes for a missing permission (AC-31.8): ProblemDetails with reason, never cached.
        Assert.Equal("permission_denied", await ForbiddenReasonAsync(response));
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        Assert.Equal(before.FullName, (await factory.EmployeeAsync(employee.Id)).FullName);
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-31.19")]
    public async Task The_403_for_a_withheld_field_comes_before_the_lookup_so_it_does_not_say_whether_the_employee_exists()
    {
        using var admin = await AdminAsync();
        var update = ValidUpdate();

        using var withField = await admin.SendWithoutAsync(HttpMethod.Put, $"{EmployeesUrl}/{Guid.NewGuid()}", Access.NoPersonal.Without, update);
        update["dateOfBirth"] = null;
        update["address"] = null;
        using var withoutField = await admin.SendWithoutAsync(HttpMethod.Put, $"{EmployeesUrl}/{Guid.NewGuid()}", Access.NoPersonal.Without, update);

        Assert.Equal(HttpStatusCode.Forbidden, withField.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, withoutField.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-31.19")]
    [Trait("AC", "AC-31.14")]
    public async Task With_sensitive_data_read_the_edit_replaces_the_whole_record_as_before()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        var update = ValidUpdate();
        // The stored address: changing it needs pay.read since slice 35 (AC-35.18).
        update["email"] = (await factory.EmployeeAsync(employee.Id)).Email;

        using var response = await admin.SendWithoutAsync(HttpMethod.Put, $"{EmployeesUrl}/{employee.Id}", Access.NoPay.Without, update);
        var detail = (await response.Content.ReadFromJsonAsync<Modules.Hr.Features.Employees.EmployeeDetail>())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Masked.Address("2 King Street, Wellington"), detail.AddressMasked);
        Assert.Equal(Masked.Date(new DateOnly(1988, 3, 4)), detail.DateOfBirthMasked);
    }

    [Theory]
    [InlineData("no-personal")]
    [InlineData("nothing")]
    [Trait("AC", "AC-31.11")]
    [Trait("AC", "AC-31.24")]
    public async Task Starting_and_completing_offboarding_answer_with_the_same_withholding_and_keep_the_note_typed_by_hr(string name)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        using var started = await admin.SendWithoutAsync(HttpMethod.Post, OffboardingUrl(employee.Id), access.Without, new { offboardingDate = OffboardingDate, notes = "Marker offboarding note" });
        var startedBody = await started.Content.ReadAsStringAsync();
        using var completed = await admin.SendWithoutAsync(HttpMethod.Post, CompleteUrl(employee.Id), access.Without);
        var completedBody = await completed.Content.ReadAsStringAsync();
        var startedDetail = System.Text.Json.JsonSerializer.Deserialize<Modules.Hr.Features.Employees.EmployeeDetail>(startedBody, System.Text.Json.JsonSerializerOptions.Web)!;
        var completedDetail = System.Text.Json.JsonSerializer.Deserialize<Modules.Hr.Features.Employees.EmployeeDetail>(completedBody, System.Text.Json.JsonSerializerOptions.Web)!;
        AssertNoFullValues(startedBody, access);
        AssertNoFullValues(completedBody, access);

        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        foreach (var detail in new[] { startedDetail, completedDetail })
        {
            Assert.Equal(access.Withheld, detail.Withheld);
            Assert.Null(detail.DateOfBirthMasked);
            Assert.Null(detail.AddressMasked);
            Assert.Null(detail.Payroll!.IrdNumberMasked);
            Assert.Null(detail.Payroll.BankAccountMasked);
            Assert.Null(detail.Payroll.VisaExpired);
            Assert.Null(detail.Payroll.VisaExpiresSoon);
            Assert.Equal("Marker offboarding note", detail.OffboardingNotes);
        }
    }

    [Fact]
    [Trait("AC", "AC-31.24")]
    public async Task Without_sensitive_data_read_payroll_does_not_exist_when_only_withheld_values_would_fill_it()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET work_rights_status = NULL WHERE id = {employee.Id}"));

        using var without = await admin.GetWithoutAsync($"{EmployeesUrl}/{employee.Id}", Access.NoPersonal.Without);
        using var full = await admin.GetWithoutAsync($"{EmployeesUrl}/{employee.Id}");

        // A payroll object with nothing visible in it would show that a withheld value exists.
        Assert.Null((await without.Content.ReadFromJsonAsync<Modules.Hr.Features.Employees.EmployeeDetail>())!.Payroll);
        Assert.NotNull((await full.Content.ReadFromJsonAsync<Modules.Hr.Features.Employees.EmployeeDetail>())!.Payroll);
    }

    [Fact]
    [Trait("AC", "AC-31.22")]
    public async Task The_visa_expired_task_needs_sensitive_data_read_besides_employees_read()
    {
        var kinds = await factory.InEmptyDatabaseAsync(async db =>
        {
            await AddActiveEmployeeAsync(db, "Visa-lapsed", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10));
            var full = await new ComplianceTasks(db, FakeMember.All).LoadAsync(DateOnly.FromDateTime(DateTime.UtcNow), CancellationToken.None);
            var withoutPersonal = await new ComplianceTasks(db, FakeMember.AllExcept(PermissionKey.SensitiveDataRead)).LoadAsync(DateOnly.FromDateTime(DateTime.UtcNow), CancellationToken.None);
            return (Full: full.Select(task => task.Kind).ToList(), WithoutPersonal: withoutPersonal.Select(task => task.Kind).ToList());
        });

        Assert.Contains(Modules.Hr.Features.Dashboard.DashboardTaskKind.VisaExpired, kinds.Full);
        Assert.DoesNotContain(Modules.Hr.Features.Dashboard.DashboardTaskKind.VisaExpired, kinds.WithoutPersonal);
    }
}
