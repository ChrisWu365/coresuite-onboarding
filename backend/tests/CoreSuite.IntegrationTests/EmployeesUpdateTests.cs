using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Replacing the profile of an employee: what is stored, what is refused, what is audited.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeesUpdateTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Update_replaces_the_whole_profile_and_returns_the_detail()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        var request = ValidUpdate();

        using var response = await PutAsync(admin, employee.Id, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<EmployeeDetail>())!;
        var detail = await GetDetailAsync(admin, employee.Id);
        foreach (var shown in new[] { body, detail })
        {
            Assert.Equal(employee.Id, shown.Id);
            Assert.Equal(employee.CandidateId, shown.CandidateId);
            Assert.Equal("Jane Doe-Smith", shown.FullName);
            Assert.Equal(request["email"], shown.Email);
            Assert.Equal("Regional Manager", shown.PositionTitle);
            Assert.Equal(new DateOnly(2027, 2, 1), shown.StartDate);
            Assert.Equal(Masked.Date(new DateOnly(1988, 3, 4)), shown.DateOfBirthMasked);
            Assert.Equal("09 123 4567", shown.Phone);
            Assert.Equal(Masked.Address("2 King Street, Wellington"), shown.AddressMasked);
            Assert.Equal("Sam Smith", shown.EmergencyContactName);
            Assert.Equal("022 123 4567", shown.EmergencyContactPhone);
            Assert.Equal("Sibling", shown.EmergencyContactRelationship);
        }

        Assert.Single(body.History, entry => entry.Action == "ProfileUpdated");
    }

    [Fact]
    public async Task Update_with_empty_or_missing_optional_fields_clears_them_in_the_database()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var body = ValidUpdate();
        body["startDate"] = null;
        body["dateOfBirth"] = null;
        body["phone"] = "";
        body["address"] = "   ";
        body["emergencyContactName"] = null;
        body.Remove("emergencyContactPhone");
        body.Remove("emergencyContactRelationship");

        using var response = await PutAsync(admin, employee.Id, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await GetDetailAsync(admin, employee.Id);
        Assert.Null(detail.StartDate);
        Assert.Null(detail.DateOfBirthMasked);
        Assert.Null(detail.Phone);
        Assert.Null(detail.AddressMasked);
        Assert.Null(detail.EmergencyContactName);
        Assert.Null(detail.EmergencyContactPhone);
        Assert.Null(detail.EmergencyContactRelationship);
        foreach (var column in new[] { "date_of_birth", "phone", "address", "emergency_contact_name", "emergency_contact_phone", "emergency_contact_relationship" })
        {
            Assert.Null(await factory.RawColumnAsync(employee.Id, column));
        }
    }

    [Fact]
    public async Task Update_changing_only_an_encrypted_field_is_saved_and_stamps_the_update()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var before = await factory.EmployeeAsync(employee.Id);
        var body = ValidUpdate();
        body["fullName"] = before.FullName;
        body["email"] = before.Email;
        body["positionTitle"] = before.PositionTitle;
        body["startDate"] = null;
        body["phone"] = "021 000 1111";
        var rawBefore = await factory.RawColumnAsync(employee.Id, "phone");

        using var response = await PutAsync(admin, employee.Id, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("021 000 1111", (await factory.EmployeeAsync(employee.Id)).Phone);
        Assert.NotEqual(rawBefore, await factory.RawColumnAsync(employee.Id, "phone"));
        Assert.True((await factory.EmployeeAsync(employee.Id)).UpdatedAt > before.UpdatedAt);
    }

    [Fact]
    public async Task Update_writes_an_audit_row_with_the_admin_actor_and_no_values()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var stored = await factory.EmployeeAsync(employee.Id);

        using var response = await PutAsync(admin, employee.Id, ValidUpdate());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var log = Assert.Single(await factory.EmployeeAuditAsync(employee.Id));
        Assert.Equal("Employee", log.EntityType);
        Assert.Equal("ProfileUpdated", log.Action);
        // The admin who converted is the admin who updates: the actor is the token's sub.
        Assert.Equal(stored.CreatedBy, log.Actor);
        Assert.True(Guid.TryParse(log.Actor, out _));
        Assert.Null(log.Reason);
        Assert.Null(log.FromStatus);
        Assert.Null(log.ToStatus);
        Assert.InRange(log.OccurredAt, DateTimeOffset.UtcNow.AddSeconds(-10), DateTimeOffset.UtcNow.AddSeconds(10));
    }

    [Fact]
    public async Task Update_of_an_unknown_employee_returns_404_and_writes_nothing()
    {
        using var admin = await AdminAsync();
        var id = Guid.NewGuid();

        using var response = await PutAsync(admin, id, ValidUpdate());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await factory.EmployeeAuditAsync(id));
    }

    public static TheoryData<string, object?, string> InvalidValues => new()
    {
        { "fullName", "", "Full name is required." },
        { "fullName", new string('n', 201), "Full name must be at most 200 characters." },
        { "email", "", "Email is required." },
        { "email", "not-an-email", "Email must be a valid email address." },
        { "email", new string('e', 320) + "@a.com", "Email must be at most 320 characters." },
        { "positionTitle", " ", "Position title is required." },
        { "positionTitle", new string('t', 201), "Position title must be at most 200 characters." },
        { "dateOfBirth", "2999-01-01", "Date of birth must be in the past." },
        { "dateOfBirth", "1800-01-01", "Date of birth must be within the last 120 years." },
        { "phone", new string('p', 51), "Phone must be at most 50 characters." },
        { "address", new string('a', 501), "Address must be at most 500 characters." },
        { "emergencyContactName", new string('c', 201), "Emergency contact name must be at most 200 characters." },
        { "emergencyContactPhone", new string('q', 51), "Emergency contact phone must be at most 50 characters." },
        { "emergencyContactRelationship", new string('r', 101), "Emergency contact relationship must be at most 100 characters." },
    };

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public async Task Update_with_an_invalid_value_returns_400_under_that_field_and_changes_nothing(string field, object? value, string message)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var before = await factory.EmployeeAsync(employee.Id);
        var body = ValidUpdate();
        body[field] = value;

        using var response = await PutAsync(admin, employee.Id, body);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, field, message);
        var after = await factory.EmployeeAsync(employee.Id);
        Assert.Equal(before.FullName, after.FullName);
        Assert.Equal(before.Phone, after.Phone);
        Assert.Equal(before.StartDate, after.StartDate);
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    [Fact]
    public async Task Update_waits_for_the_row_lock_of_the_employee()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.TenantDb();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR UPDATE");

        var request = PutAsync(admin, employee.Id, ValidUpdate());
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The update finished while another transaction held the employee's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, (await factory.EmployeeAuditAsync(employee.Id)).Count(log => log.Action == EmployeeAuditActions.ProfileUpdated));
    }

    [Fact]
    [Trait("AC", "AC-31.19")]
    public async Task An_edit_without_keepPersonalDetails_is_400_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var before = await factory.EmployeeAsync(employee.Id);
        // What a tab with the old bundle sends: the personal fields as null and no flag. Read as "false" it would erase both stored values.
        var body = ValidUpdate("Must Not Be Saved");
        body["dateOfBirth"] = null;
        body["address"] = null;
        body.Remove("keepPersonalDetails");

        using var response = await PutAsync(admin, employee.Id, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var after = await factory.EmployeeAsync(employee.Id);
        Assert.Equal(before.FullName, after.FullName);
        Assert.NotNull(before.DateOfBirth);
        Assert.Equal(before.DateOfBirth, after.DateOfBirth);
        Assert.NotNull(before.Address);
        Assert.Equal(before.Address, after.Address);
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }
}
