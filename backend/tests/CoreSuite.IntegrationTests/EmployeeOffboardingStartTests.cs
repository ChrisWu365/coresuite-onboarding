using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Employees;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.EmployeeActivationKit;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Starting offboarding: from which statuses, what it records, what it refuses.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeOffboardingStartTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-06.6")]
    public async Task Starting_from_active_sets_the_status_and_date_and_audits_only_the_date()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        const string notes = "Moving overseas; spouse is unwell (CONFIDENTIAL-NOTE)";

        var detail = await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = OffboardingDate, notes = $"  {notes}  " });

        Assert.Equal(LifecycleStatus.OffboardingInProgress, detail.LifecycleStatus);
        Assert.Equal(new DateOnly(2026, 3, 31), detail.OffboardingDate);
        Assert.Null(detail.EndDate);
        Assert.Equal(notes, detail.OffboardingNotes);
        Assert.Equal(notes, (await GetDetailAsync(admin, employee.Id)).OffboardingNotes);
        var log = Assert.Single(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingStarted));
        Assert.Equal((nameof(LifecycleStatus.Active), nameof(LifecycleStatus.OffboardingInProgress), OffboardingDate), (log.FromStatus, log.ToStatus, log.Reason));
        Assert.DoesNotContain("CONFIDENTIAL-NOTE", string.Join('|', (await factory.EmployeeAuditAsync(employee.Id)).Select(row => row.Reason)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-06.6")]
    public async Task The_notes_are_stored_encrypted_and_blank_notes_are_stored_as_none()
    {
        using var admin = await AdminAsync();
        var withNotes = await factory.NewActiveEmployeeAsync(admin);
        var blank = await factory.NewActiveEmployeeAsync(admin);

        await StartOffboardingOkAsync(admin, withNotes.Id, new { offboardingDate = OffboardingDate, notes = "CONFIDENTIAL-NOTE" });
        var detail = await StartOffboardingOkAsync(admin, blank.Id, new { offboardingDate = OffboardingDate, notes = "   " });

        var raw = await factory.RawOffboardingNotesAsync(withNotes.Id);
        Assert.False(string.IsNullOrEmpty(raw));
        Assert.DoesNotContain("CONFIDENTIAL", raw, StringComparison.Ordinal);
        Assert.Null(detail.OffboardingNotes);
        Assert.Null(await factory.RawOffboardingNotesAsync(blank.Id));
    }

    [Fact]
    [Trait("AC", "AC-06.6")]
    public async Task Notes_of_2000_characters_are_accepted_and_longer_ones_return_400()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);

        using var tooLong = await StartOffboardingAsync(admin, employee.Id, new { offboardingDate = OffboardingDate, notes = new string('x', 2001) });

        await AssertFieldErrorAsync(tooLong, HttpStatusCode.BadRequest, "notes", "Notes must be at most 2000 characters.");
        Assert.Equal(LifecycleStatus.Active, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
        var detail = await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = OffboardingDate, notes = new string('x', 2000) });
        Assert.Equal(2000, detail.OffboardingNotes!.Length);
    }

    [Theory]
    [Trait("AC", "AC-06.6")]
    [InlineData("{}")]
    [InlineData("{\"offboardingDate\":\"0001-01-01\"}")]
    public async Task A_missing_offboarding_date_returns_400_and_changes_nothing(string json)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        using var response = await admin.PostAsync(OffboardingUrl(employee.Id), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(LifecycleStatus.Active, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
        Assert.Empty(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingStarted));
    }

    [Fact]
    [Trait("AC", "AC-06.7")]
    public async Task An_onboarding_employee_can_start_offboarding_without_the_guards_and_contracts_are_left_alone()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);

        var detail = await StartOffboardingOkAsync(admin, employee.Id);

        Assert.Equal(LifecycleStatus.OffboardingInProgress, detail.LifecycleStatus);
        var log = Assert.Single(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingStarted));
        Assert.Equal((nameof(LifecycleStatus.OnboardingInProgress), nameof(LifecycleStatus.OffboardingInProgress)), (log.FromStatus, log.ToStatus));
        Assert.Equal(ContractStatus.ReadyToSend, Assert.Single(await factory.ContractsOfAsync(employee.Id), row => row.Id == contract.Id).Status);
    }

    [Fact]
    [Trait("AC", "AC-06.11")]
    public async Task Starting_twice_returns_409_and_keeps_the_first_date_and_notes()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        await StartOffboardingOkAsync(admin, employee.Id, new { offboardingDate = OffboardingDate, notes = "first" });

        using var response = await StartOffboardingAsync(admin, employee.Id, new { offboardingDate = "2026-05-01", notes = "second" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var stored = await GetDetailAsync(admin, employee.Id);
        Assert.Equal((new DateOnly(2026, 3, 31), "first"), (stored.OffboardingDate, stored.OffboardingNotes));
        Assert.Single(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingStarted));
    }

    [Fact]
    [Trait("AC", "AC-06.11")]
    public async Task Completing_without_starting_returns_409_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);

        using var response = await CompleteOffboardingAsync(admin, employee.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(LifecycleStatus.Active, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
        Assert.Empty(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingCompleted));
    }

    [Fact]
    [Trait("AC", "AC-06.11")]
    public async Task An_inactive_employee_cannot_be_reactivated_or_offboarded_again()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewInactiveEmployeeAsync(admin);

        using var activate = await ActivateAsync(admin, employee.Id, new { overrideReason = "Rehired" });
        using var start = await StartOffboardingAsync(admin, employee.Id);
        using var complete = await CompleteOffboardingAsync(admin, employee.Id);

        Assert.All([activate, start, complete], response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        Assert.Equal(LifecycleStatus.Inactive, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
        Assert.Single(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingCompleted));
    }

    [Fact]
    [Trait("AC", "AC-06.11")]
    public async Task An_employee_in_offboarding_cannot_be_activated()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewOffboardingEmployeeAsync(admin);

        using var response = await ActivateAsync(admin, employee.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(LifecycleStatus.OffboardingInProgress, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-06.11")]
    public async Task An_unknown_employee_returns_404_on_both_endpoints()
    {
        using var admin = await AdminAsync();

        using var start = await StartOffboardingAsync(admin, Guid.NewGuid());
        using var complete = await CompleteOffboardingAsync(admin, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, start.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, complete.StatusCode);
    }
}
