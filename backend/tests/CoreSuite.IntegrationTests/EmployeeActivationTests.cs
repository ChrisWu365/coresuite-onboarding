using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;
using static CoreSuite.IntegrationTests.EmployeeActivationKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Activating an employee: the readiness guard, the admin override and what counts as H&amp;S compliance.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeeActivationTests(ApiFactory factory)
{
    private const string NoContract = "No signed contract";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task AssertNotActivatedAsync(Guid employeeId)
    {
        Assert.Equal(LifecycleStatus.OnboardingInProgress, (await factory.EmployeeAsync(employeeId)).LifecycleStatus);
        Assert.Empty(await factory.ActivationAuditAsync(employeeId));
    }

    [Fact]
    [Trait("AC", "AC-06.1")]
    public async Task A_ready_employee_becomes_active_and_the_audit_row_records_the_change()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        await factory.AcknowledgeAsync(Assert.Single(await factory.AcksOfDocumentAsync(document.Id), row => row.EmployeeId == employee.Id).Id);

        var detail = await ActivateOkAsync(admin, employee.Id);

        Assert.Equal(LifecycleStatus.Active, detail.LifecycleStatus);
        Assert.Equal(LifecycleStatus.Active, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
        var log = Assert.Single(await factory.ActivationAuditAsync(employee.Id));
        Assert.Equal("OnboardingInProgress", log.FromStatus);
        Assert.Equal("Active", log.ToStatus);
        Assert.Null(log.Reason);
        Assert.Equal((await factory.EmployeeAsync(employee.Id)).UpdatedBy, log.Actor);
        Assert.Contains(detail.History, entry => entry.Action == "EmployeeActivated");
    }

    [Theory]
    [Trait("AC", "AC-06.2")]
    [InlineData(true, true, new[] { NoContract, "H&S: 1 pending" })]
    [InlineData(true, false, new[] { NoContract })]
    [InlineData(false, true, new[] { "H&S: 1 pending" })]
    public async Task Unmet_items_without_an_override_return_409_listing_each_and_change_nothing(bool noContract, bool pendingHs, string[] expected)
    {
        using var admin = await AdminAsync();
        var employee = noContract ? await factory.NewEmployeeAsync(admin) : await factory.NewSignedEmployeeAsync(admin);
        if (pendingHs)
        {
            await AssignHsOkAsync(admin, (await CreateHsOkAsync(admin)).Id, employee.Id);
        }

        using var response = await ActivateAsync(admin, employee.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(expected, await MissingItemsAsync(response));
        await AssertNotActivatedAsync(employee.Id);
    }

    [Fact]
    [Trait("AC", "AC-06.3")]
    public async Task A_valid_override_activates_and_the_audit_row_stores_the_reason_and_the_unmet_items()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        await AssignHsOkAsync(admin, (await CreateHsOkAsync(admin)).Id, employee.Id);

        var detail = await ActivateOkAsync(admin, employee.Id, new { overrideReason = "  Paper contract on file  " });

        Assert.Equal(LifecycleStatus.Active, detail.LifecycleStatus);
        var log = Assert.Single(await factory.ActivationAuditAsync(employee.Id));
        Assert.Equal("Override: Paper contract on file | Unmet: No signed contract; H&S: 1 pending", log.Reason);
    }

    [Theory]
    [Trait("AC", "AC-06.3")]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("   ", true)]
    [InlineData("tooLong", false)]
    [InlineData("tooLong", true)]
    public async Task A_blank_or_over_long_override_reason_returns_400_whether_or_not_items_are_unmet(string reason, bool ready)
    {
        using var admin = await AdminAsync();
        var employee = ready ? await factory.NewSignedEmployeeAsync(admin) : await factory.NewEmployeeAsync(admin);
        var overrideReason = reason == "tooLong" ? new string('x', 501) : reason;

        using var response = await ActivateAsync(admin, employee.Id, new { overrideReason });

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "overrideReason", "The override reason must be 1 to 500 characters and not blank.");
        await AssertNotActivatedAsync(employee.Id);
    }

    [Fact]
    [Trait("AC", "AC-06.3")]
    public async Task An_override_reason_of_exactly_500_characters_is_accepted()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        var detail = await ActivateOkAsync(admin, employee.Id, new { overrideReason = new string('x', 500) });

        Assert.Equal(LifecycleStatus.Active, detail.LifecycleStatus);
        Assert.Equal($"Override: {new string('x', 500)} | Unmet: No signed contract", Assert.Single(await factory.ActivationAuditAsync(employee.Id)).Reason);
    }

    [Fact]
    [Trait("AC", "AC-06.3")]
    public async Task A_reason_given_when_nothing_is_unmet_is_not_recorded_as_an_override()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);

        await ActivateOkAsync(admin, employee.Id, new { overrideReason = "Just in case" });

        Assert.Null(Assert.Single(await factory.ActivationAuditAsync(employee.Id)).Reason);
    }

    [Fact]
    [Trait("AC", "AC-06.4")]
    public async Task Activating_an_active_employee_returns_409_and_writes_no_second_audit_row()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);

        using var plain = await ActivateAsync(admin, employee.Id);
        using var overridden = await ActivateAsync(admin, employee.Id, new { overrideReason = "Again" });

        foreach (var response in new[] { plain, overridden })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("'Activate' is not allowed while the employee is Active.", await ErrorAsync(response, "status"));
        }

        Assert.Equal(LifecycleStatus.Active, (await factory.EmployeeAsync(employee.Id)).LifecycleStatus);
        Assert.Single(await factory.ActivationAuditAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-06.4")]
    public async Task Activating_an_unknown_employee_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await ActivateAsync(admin, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-06.5")]
    public async Task A_pending_acknowledgement_of_an_optional_document_does_not_block()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        using var created = await PostHsAsync(admin, Pdf(), "Optional reading", isMandatory: false);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var optional = await created.Content.ReadFromJsonAsync<HsDocumentResponse>();
        await AssignHsOkAsync(admin, optional!.Id, employee.Id);

        var detail = await ActivateOkAsync(admin, employee.Id);

        Assert.Equal(LifecycleStatus.Active, detail.LifecycleStatus);
        Assert.Equal(HsAcknowledgementStatus.Pending, Assert.Single(await factory.AcksOfAsync(optional.Id, employee.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-06.5")]
    public async Task A_pending_acknowledgement_of_an_inactive_document_does_not_block()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        using (var deactivated = await SetActiveAsync(admin, document.Id, false))
        {
            Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        }

        var detail = await ActivateOkAsync(admin, employee.Id);

        Assert.Equal(LifecycleStatus.Active, detail.LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-06.5")]
    public async Task An_old_version_that_is_still_pending_does_not_block_once_the_current_version_is_acknowledged()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        await PublishOkAsync(admin, document.Id);
        var rows = await factory.AcksOfAsync(document.Id, employee.Id);
        Assert.Equal([1, 2], rows.Select(row => row.DocumentVersion));

        using var blocked = await ActivateAsync(admin, employee.Id);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal(["H&S: 1 pending"], await MissingItemsAsync(blocked));

        await factory.AcknowledgeAsync(rows[1].Id);
        var detail = await ActivateOkAsync(admin, employee.Id);

        Assert.Equal(LifecycleStatus.Active, detail.LifecycleStatus);
        Assert.Equal(HsAcknowledgementStatus.Pending, (await factory.AcksOfAsync(document.Id, employee.Id))[0].Status);
    }
}
