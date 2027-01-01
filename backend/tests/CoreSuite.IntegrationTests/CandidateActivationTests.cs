using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.DashboardKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The activation of a worker (Slice 17): one Active employee per candidate, what moves, what is audited, who may.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateActivationTests(ApiFactory factory)
{
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-17.3")]
    [Trait("AC", "AC-17.6")]
    public async Task Activating_a_ready_candidate_creates_one_active_employee_and_hands_over_its_documents()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.InductedAsync(admin);
        using var upload = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.HsDocs);
        var documentsBefore = await factory.DocumentsOfAsync(id);
        var candidateBefore = await factory.CandidateAsync(id);

        using var response = await PostActivateAsync(admin, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"lifecycleStatus\":\"Active\"", json);
        var body = JsonSerializer.Deserialize<EmployeeResponse>(json, JsonSerializerOptions.Web)!;
        var employee = Assert.Single(await factory.EmployeesOfAsync(id));
        Assert.Equal(body.Id, employee.Id);
        // Created directly Active, never OnboardingInProgress, with the candidate's identity and the stamp of the administrator.
        Assert.Equal(LifecycleStatus.Active, employee.LifecycleStatus);
        Assert.Equal((candidateBefore.FullName, candidateBefore.Email, candidateBefore.PositionTitle), (employee.FullName, employee.Email, employee.PositionTitle));
        Assert.Equal(candidateBefore.StartDate, employee.StartDate);
        Assert.Equal(candidateBefore.CreatedBy, employee.CreatedBy);
        Assert.InRange(body.CreatedAt, DateTimeOffset.UtcNow - ClockTolerance, DateTimeOffset.UtcNow + ClockTolerance);

        var candidate = await factory.CandidateAsync(id);
        Assert.Equal(CandidateStatus.Active, candidate.Status);
        Assert.Equal(employee.Id, candidate.ConvertedEmployeeId);
        // The uploads, the signed agreement PDF and the H&S acknowledgement PDF all belong to the employee, and still to the candidate.
        var documents = await factory.DocumentsOfAsync(id);
        Assert.Equal(documentsBefore.Count, documents.Count);
        Assert.True(documents.Count >= 3);
        Assert.All(documents, document => Assert.Equal(employee.Id, document.EmployeeId));

        var logs = await factory.AuditLogsAsync(id);
        var activated = logs[^1];
        Assert.Equal(CandidateAuditActions.Activated, activated.Action);
        Assert.Equal(("ReadyForActivation", "Active", employee.Id.ToString()), (activated.FromStatus, activated.ToStatus, activated.Reason));
        Assert.True(Guid.TryParse(activated.Actor, out _));
        Assert.Single(logs, log => log.Action == CandidateAuditActions.Activated);
        var employeeActivated = Assert.Single(await factory.ActivationAuditAsync(employee.Id));
        Assert.Equal(("OnboardingInProgress", "Active"), (employeeActivated.FromStatus, employeeActivated.ToStatus));
        // The feed and the histories order by time: the candidate's row is the latest of the whole activation.
        Assert.True(activated.OccurredAt > employeeActivated.OccurredAt);
        var contract = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        var moved = Assert.Single(await factory.ContractAuditAsync(contract.Id), log => log.Action == ContractAuditActions.AssignedToEmployee);
        Assert.True(activated.OccurredAt > moved.OccurredAt);
        Assert.All(await factory.EmployeeAuditAllAsync(employee.Id), log => Assert.True(activated.OccurredAt >= log.OccurredAt));
        Assert.Equal(id, (await ActivityAsync(admin))[0].EntityId);
    }

    [Fact]
    [Trait("AC", "AC-17.3")]
    [Trait("AC", "AC-17.15a")]
    public async Task The_payroll_and_right_to_work_details_are_copied_encrypted_and_shown_on_the_employee()
    {
        using var admin = await AdminAsync();
        var (employee, candidateId, _) = await factory.ActivateWorkerAsync(admin);
        var candidate = await factory.CandidateAsync(candidateId);
        var stored = await factory.EmployeeAsync(employee.Id);

        Assert.Equal((candidate.IrdNumber, candidate.TaxCode, candidate.KiwiSaverStatus, candidate.KiwiSaverRate, candidate.BankAccount, candidate.WorkRightsStatus, candidate.VisaExpiryDate),
            (stored.IrdNumber, stored.TaxCode, stored.KiwiSaverStatus, stored.KiwiSaverRate, stored.BankAccount, stored.WorkRightsStatus, stored.VisaExpiryDate));
        Assert.NotNull(stored.IrdNumber);
        Assert.NotNull(stored.BankAccount);
        // Encrypted at rest like the candidate's wizard fields.
        // The candidate of the kit is a citizen, so its visa expiry date is empty and stays NULL.
        var columns = new (string Column, string? Plain)[]
        {
            ("ird_number", stored.IrdNumber), ("bank_account", stored.BankAccount), ("tax_code", stored.TaxCode),
            ("kiwisaver_status", stored.KiwiSaverStatus?.ToString()),
            ("kiwisaver_rate", stored.KiwiSaverRate?.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("work_rights_status", stored.WorkRightsStatus?.ToString()),
            ("visa_expiry_date", stored.VisaExpiryDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)),
        };
        Assert.NotNull(stored.TaxCode);
        Assert.NotNull(stored.KiwiSaverStatus);
        Assert.NotNull(stored.KiwiSaverRate);
        Assert.NotNull(stored.WorkRightsStatus);
        foreach (var (column, plain) in columns)
        {
            var raw = await factory.RawColumnAsync(employee.Id, column);
            if (plain is null)
            {
                Assert.Null(raw);
                continue;
            }

            Assert.NotEqual(plain, raw);
            // A short value such as the tax code could occur by chance inside base64 text, so only a long one is searched for.
            if (plain.Length >= 8)
            {
                Assert.DoesNotContain(plain, raw!);
            }
        }

        var detail = await GetDetailAsync(admin, employee.Id);
        var payroll = Assert.IsType<EmployeePayrollResponse>(detail.Payroll);
        // The detail holds the partly hidden values (slice 41); the full ones are asserted above, on the stored columns.
        Assert.Equal(
            (Masked.Digits(stored.IrdNumber!, 3), stored.TaxCode is not null, stored.KiwiSaverStatus is not null, Masked.Digits(stored.BankAccount!, 4), stored.WorkRightsStatus, stored.VisaExpiryDate is { } visaExpiry ? Masked.Date(visaExpiry) : null),
            (payroll.IrdNumberMasked, payroll.TaxCodeProvided, payroll.KiwiSaverProvided, payroll.BankAccountMasked, payroll.WorkRightsStatus, payroll.VisaExpiryMasked));
        using var json = await admin.GetAsync($"{EmployeesUrl}/{employee.Id}");
        Assert.Contains("\"workRightsStatus\":\"NzCitizen\"", await json.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-17.15a")]
    public async Task An_employee_without_payroll_details_shows_none()
    {
        using var admin = await AdminAsync();
        var legacy = await factory.NewLegacyEmployeeAsync(admin);

        Assert.Null((await GetDetailAsync(admin, legacy.Id)).Payroll);
    }

    [Theory]
    [InlineData(CandidateStatus.Invited)]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ContractReady)]
    [InlineData(CandidateStatus.ContractSigned)]
    [InlineData(CandidateStatus.Closed)]
    [Trait("AC", "AC-17.8")]
    public async Task A_candidate_in_any_other_status_returns_409_and_changes_nothing(CandidateStatus status)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, status);

        using var response = await PostActivateAsync(admin, id);

        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "status", TransitionRefusal.Message("candidate", status));
        Assert.Empty(await factory.EmployeesOfAsync(id));
        Assert.Equal(status, (await factory.CandidateAsync(id)).Status);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-17.7")]
    public async Task A_second_activation_answers_with_the_same_employee_and_writes_nothing()
    {
        using var admin = await AdminAsync();
        var (first, id, _) = await factory.ActivateWorkerAsync(admin);
        var employeeAudit = (await factory.EmployeeAuditAllAsync(first.Id)).Count;
        var candidateAudit = (await factory.AuditLogsAsync(id)).Count;
        var acknowledgements = await factory.QueryAsync(db => db.HsAcknowledgements.CountAsync(row => row.EmployeeId == first.Id));
        var jobs = (await factory.JobsOfAsync(first.Id)).Count;
        var updatedAt = (await factory.EmployeeAsync(first.Id)).UpdatedAt;

        var second = await ActivateOkAsync(admin, id);

        Assert.Equal(first.Id, second.Id);
        Assert.Single(await factory.EmployeesOfAsync(id));
        Assert.Equal(employeeAudit, (await factory.EmployeeAuditAllAsync(first.Id)).Count);
        Assert.Equal(candidateAudit, (await factory.AuditLogsAsync(id)).Count);
        Assert.Equal(acknowledgements, await factory.QueryAsync(db => db.HsAcknowledgements.CountAsync(row => row.EmployeeId == first.Id)));
        Assert.Equal(jobs, (await factory.JobsOfAsync(first.Id)).Count);
        Assert.Equal(updatedAt, (await factory.EmployeeAsync(first.Id)).UpdatedAt);
    }

    [Fact]
    [Trait("AC", "AC-17.9")]
    public async Task A_visa_that_has_expired_returns_409_right_to_work_expired_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        var id = (await CreateAsync(admin)).Candidate.Id;
        // The wizard refuses a past expiry, so the candidate is walked through it five days ago, when the visa was still valid.
        var past = DateTimeOffset.UtcNow.AddDays(-5);
        await ChangeAsync(factory, id, candidate =>
        {
            candidate.Fill(past);
            candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2), past);
            candidate.Submit(past, hasRightToWorkDocument: true);
            candidate.AgreementGeneratedOnSubmit();
            candidate.SignAgreement();
            candidate.CompleteInduction();
        });

        using var response = await PostActivateAsync(admin, id);

        await AssertFieldErrorAsync(
            response, HttpStatusCode.Conflict, "status", "The right to work has expired: the visa expiry date is in the past.");
        Assert.Empty(await factory.EmployeesOfAsync(id));
        Assert.Equal(CandidateStatus.ReadyForActivation, (await factory.CandidateAsync(id)).Status);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-17.11")]
    public async Task An_unknown_candidate_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await PostActivateAsync(admin, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    [Trait("AC", "AC-17.11")]
    public async Task An_unauthenticated_request_returns_401_and_a_user_without_a_membership_403()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        using var anonymous = factory.CreateClient();
        using var staff = await factory.CreateStaffClientAsync();

        using var unauthenticated = await PostActivateAsync(anonymous, id);
        using var forbidden = await PostActivateAsync(staff, id);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Empty(await factory.EmployeesOfAsync(id));
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }
}
