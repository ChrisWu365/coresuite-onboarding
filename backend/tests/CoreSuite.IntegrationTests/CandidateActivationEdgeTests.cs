using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The edges of the activation (Slice 17): the unique-index backstop, the removed routes and the payroll card of an employee.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateActivationEdgeTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-17.12")]
    [Trait("AC", "AC-17.13")]
    public async Task The_interim_convert_the_employee_activation_and_the_onboarding_panel_are_gone()
    {
        using var admin = await AdminAsync();

        using var convert = await admin.PostAsync($"{CandidatesUrl}/{Guid.NewGuid()}/convert", null);
        using var activateEmployee = await admin.PostAsJsonAsync($"{EmployeesUrl}/{Guid.NewGuid()}/activate", new { });
        using var onboarding = await admin.GetAsync("/api/admin/dashboard/onboarding");

        Assert.All([convert, activateEmployee, onboarding], response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }

    [Fact]
    [Trait("AC", "AC-17.7")]
    public async Task An_employee_row_that_already_exists_for_the_candidate_is_the_answer_and_the_unique_index_backs_it()
    {
        // The row lock and the pointer make every ordinary repeat answer first. This is the last line behind them: an employee
        // that exists although the candidate does not point at it (written past the entity). The activation rolls back whole.
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        using var upload = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.HsDocs);
        var strayId = Guid.NewGuid();
        // A real ciphertext (for another address): the duplicate-email check reads every employee's email.
        var strayEmail = factory.Services.GetRequiredService<IFieldProtector>().Protect($"stray-{strayId:N}@example.com", $"hr.employees.email|{strayId:D}");
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO hr.employees (id, tenant_id, candidate_id, full_name, email, position_title, lifecycle_status, created_at, updated_at)
            VALUES ({strayId}, {DefaultTenant.Id}, {id}, 'Stray Row', {strayEmail}, 'Site Manager', 'OnboardingInProgress', now(), now())
            """));
        try
        {
            var answer = await ActivateOkAsync(admin, id);

            Assert.Equal(strayId, answer.Id);
            Assert.Null((await factory.CandidateAsync(id)).ConvertedEmployeeId);
            Assert.Null(Assert.Single(await factory.DocumentsOfAsync(id)).EmployeeId);
            Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded], await factory.AuditActionsAsync(id));
            Assert.Equal(1, await factory.QueryAsync(db => db.Database
                .SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM hr.employees WHERE candidate_id = {id}""").SingleAsync()));
        }
        finally
        {
            // The database is shared: the stray row must not be seen by a later test.
            await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"DELETE FROM hr.employees WHERE id = {strayId}"));
        }

        var employee = await ActivateOkAsync(admin, id);
        Assert.Equal(employee.Id, Assert.Single(await factory.DocumentsOfAsync(id)).EmployeeId);
    }

    [Fact]
    [Trait("AC", "AC-17.15a")]
    public async Task The_payroll_card_flags_a_visa_whose_expiry_date_is_before_the_New_Zealand_today()
    {
        using var admin = await AdminAsync();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland")).DateTime);
        var expired = await EmployeeWithVisaAsync(admin, today.AddDays(-1));
        var lastDay = await EmployeeWithVisaAsync(admin, today);
        var later = await EmployeeWithVisaAsync(admin, today.AddYears(1));

        Assert.True((await GetDetailAsync(admin, expired)).Payroll!.VisaExpired);
        Assert.False((await GetDetailAsync(admin, lastDay)).Payroll!.VisaExpired);
        Assert.False((await GetDetailAsync(admin, later)).Payroll!.VisaExpired);
    }

    // Activation refuses a lapsed visa, so a row with one is built through the entity, as a visa that lapsed after the activation.
    private async Task<Guid> EmployeeWithVisaAsync(HttpClient admin, DateOnly expiry)
    {
        var candidateId = (await CreateAsync(admin)).Candidate.Id;
        var employee = Employee.Create(
            candidateId, "Visa Holder", $"visa-{Guid.NewGuid():N}@example.com", "Site Manager",
            payroll: new EmployeePayroll(null, "M", null, null, null, WorkRightsStatus.WorkVisa, expiry));
        await factory.QueryAsync(async db =>
        {
            db.Employees.Add(employee);
            return await db.SaveChangesAsync();
        });
        return employee.Id;
    }
}