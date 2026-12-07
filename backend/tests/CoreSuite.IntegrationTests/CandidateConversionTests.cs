using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Turning an approved candidate into an employee: one employee per candidate, documents handed over, audited.</summary>
[Collection(SharedApiDefinition.Name)]
public class CandidateConversionTests(ApiFactory factory)
{
    private const string AlreadyConverted = "The candidate has already been converted to an employee.";

    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Converting_an_approved_candidate_creates_the_employee_and_hands_over_its_documents()
    {
        using var admin = await AdminAsync();
        using var anonymous = factory.CreateClient();
        var created = await CreateAsync(admin, fullName: "Mere Tane");
        var id = created.Candidate.Id;
        await UploadAsync(anonymous, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs);
        await factory.MoveToAsync(id, CandidateStatus.ReadyForActivation);
        using var contract = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.SignedContracts);
        Assert.Equal(HttpStatusCode.Created, contract.StatusCode);

        using var response = await PostConvertAsync(admin, id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"lifecycleStatus\":\"OnboardingInProgress\"", json);
        var body = (await response.Content.ReadFromJsonAsync<EmployeeResponse>())!;
        Assert.NotEqual(Guid.Empty, body.Id);
        Assert.Equal(id, body.CandidateId);
        Assert.Equal("Mere Tane", body.FullName);
        Assert.Equal(created.Candidate.Email, body.Email);
        Assert.Equal("Site Manager", body.PositionTitle);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, body.LifecycleStatus);
        Assert.InRange(body.CreatedAt, DateTimeOffset.UtcNow - ClockTolerance, DateTimeOffset.UtcNow + ClockTolerance);

        // The stored employee is the one in the response, stamped with the administrator who converted.
        var candidate = await factory.CandidateAsync(id);
        var employee = Assert.Single(await factory.EmployeesOfAsync(id));
        Assert.Equal(body.Id, employee.Id);
        Assert.Equal("Mere Tane", employee.FullName);
        Assert.Equal(created.Candidate.Email, employee.Email);
        Assert.Equal("Site Manager", employee.PositionTitle);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, employee.LifecycleStatus);
        Assert.Equal(candidate.CreatedBy, employee.CreatedBy);

        // The candidate is done (Active) and points at its employee.
        Assert.Equal(CandidateStatus.Active, candidate.Status);
        Assert.Equal(employee.Id, candidate.ConvertedEmployeeId);

        // Both documents, whoever uploaded them, now belong to the employee and still to the candidate.
        var documents = await factory.DocumentsOfAsync(id);
        Assert.Equal(2, documents.Count);
        Assert.All(documents, document => Assert.Equal(employee.Id, document.EmployeeId));
        Assert.All(documents, document => Assert.Equal(id, document.CandidateId));
        Assert.Equal(2, await factory.QueryAsync(db => db.Documents.CountAsync(document => document.EmployeeId == employee.Id)));

        var logs = await factory.AuditLogsAsync(id);
        Assert.Equal(
            [
                CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded, CandidateAuditActions.DocumentUploaded,
                CandidateAuditActions.ConvertedToEmployee,
            ],
            logs.Select(log => log.Action));
        var conversion = logs[^1];
        Assert.True(Guid.TryParse(conversion.Actor, out _));
        Assert.Equal(logs[0].Actor, conversion.Actor);
        Assert.Equal(AuditLog.CandidateEntity, conversion.EntityType);
        Assert.Equal("ReadyForActivation", conversion.FromStatus);
        Assert.Equal("Active", conversion.ToStatus);
        // The row names the employee the conversion created.
        Assert.Equal(employee.Id.ToString(), conversion.Reason);
    }

    [Fact]
    public async Task The_candidate_detail_shows_the_employee_after_conversion()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        var before = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;

        var employee = await ConvertAsync(admin, id);

        var after = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        Assert.Null(before.ConvertedEmployeeId);
        Assert.Equal(employee.Id, after.ConvertedEmployeeId);
        Assert.Equal(CandidateStatus.Active, after.Status);
        Assert.Equal(CandidateAuditActions.ConvertedToEmployee, after.History[^1].Action);
    }

    [Fact]
    public async Task A_candidate_without_documents_can_be_converted()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);

        var body = await ConvertAsync(admin, id);

        var employee = Assert.Single(await factory.EmployeesOfAsync(id));
        Assert.Equal(body.Id, employee.Id);
        Assert.Equal(employee.Id, (await factory.CandidateAsync(id)).ConvertedEmployeeId);
        Assert.Empty(await factory.DocumentsOfAsync(id));
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.ConvertedToEmployee], await factory.AuditActionsAsync(id));
    }

    [Theory]
    [InlineData(CandidateStatus.Invited)]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.Active)]
    [InlineData(CandidateStatus.Rejected)]
    [Trait("AC", "AC-13.23")]
    [Trait("AC", "AC-13.7")]
    public async Task Converting_a_candidate_with_no_agreement_out_and_not_ready_for_activation_returns_409_and_changes_nothing(CandidateStatus status)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, status);

        using var response = await PostConvertAsync(admin, id);

        await AssertFieldErrorAsync(
            response, HttpStatusCode.Conflict, "status", $"'Convert' is not allowed while the candidate is {status}.");
        Assert.Empty(await factory.EmployeesOfAsync(id));
        var candidate = await factory.CandidateAsync(id);
        Assert.Equal(status, candidate.Status);
        Assert.Null(candidate.ConvertedEmployeeId);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-13.7")]
    public async Task A_second_conversion_returns_409_and_leaves_the_first_employee_alone()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        using var upload = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.HsDocs);
        var first = await ConvertAsync(admin, id);

        using var second = await PostConvertAsync(admin, id);

        await AssertFieldErrorAsync(second, HttpStatusCode.Conflict, "status", AlreadyConverted);
        Assert.Equal(first.Id, Assert.Single(await factory.EmployeesOfAsync(id)).Id);
        Assert.Equal(first.Id, (await factory.CandidateAsync(id)).ConvertedEmployeeId);
        Assert.Equal(first.Id, Assert.Single(await factory.DocumentsOfAsync(id)).EmployeeId);
        Assert.Equal(
            [CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded, CandidateAuditActions.ConvertedToEmployee],
            await factory.AuditActionsAsync(id));
    }

    [Fact]
    public async Task An_employee_row_that_already_exists_for_the_candidate_makes_the_unique_index_refuse_a_second_one()
    {
        // The row lock and the entity guard stop every ordinary double conversion. This is the last line behind
        // them: an employee that exists although the candidate does not point at it (written past the entity).
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        using var upload = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.HsDocs);
        var strayId = Guid.NewGuid();
        // A real ciphertext (for another address): the duplicate-email check reads every employee's email.
        var strayEmail = factory.Services.GetRequiredService<IFieldProtector>()
            .Protect($"stray-{strayId:N}@example.com", $"hr.employees.email|{strayId:D}");
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO hr.employees (id, candidate_id, full_name, email, position_title, lifecycle_status, created_at, updated_at)
            VALUES ({strayId}, {id}, 'Stray Row', {strayEmail}, 'Site Manager', 'OnboardingInProgress', now(), now())
            """));
        try
        {
            using var response = await PostConvertAsync(admin, id);

            await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "status", AlreadyConverted);
            // The whole conversion was rolled back: no pointer, no document hand-over, no audit entry.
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

        // With the stray row gone the candidate converts normally.
        var employee = await ConvertAsync(admin, id);
        Assert.Equal(employee.Id, Assert.Single(await factory.DocumentsOfAsync(id)).EmployeeId);
    }

    [Fact]
    public async Task An_unknown_candidate_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await PostConvertAsync(admin, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }
}
