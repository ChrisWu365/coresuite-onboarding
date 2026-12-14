using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 26: a person whose employment ended can be hired again, as a new record linked to the old one.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class RehireTests(ApiFactory factory)
{
    private const string EmployedMessage = "This person is still employed. Complete their offboarding first.";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static Task<HttpResponseMessage> PostCreateAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync(CandidatesUrl, new { fullName = "Jane Doe", email, positionTitle = "Cook", payRate = 25.5m, startDate = FutureStartDate, sendEmail = false });

    private static async Task<CandidateDetail> CandidateDetailAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;

    /// <summary>An employee that has been offboarded and is Inactive; its email is the one a returning person would use.</summary>
    private Task<(Guid Id, string Email)> FormerEmployeeAsync(HttpClient admin) => FormerEmployeeAsync(factory, admin);

    internal static async Task<(Guid Id, string Email)> FormerEmployeeAsync(ApiFactory factory, HttpClient admin)
    {
        var employee = await factory.NewInactiveEmployeeAsync(admin);
        return (employee.Id, (await factory.EmployeeAsync(employee.Id)).Email);
    }

    [Fact]
    [Trait("AC", "AC-26.1")]
    public async Task A_candidate_created_with_the_email_of_an_inactive_employee_shows_the_previous_employment()
    {
        using var admin = await AdminAsync();
        var (formerId, email) = await FormerEmployeeAsync(admin);
        var former = await GetDetailAsync(admin, formerId);
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);

        using var response = await PostCreateAsync(admin, email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;
        var detail = await CandidateDetailAsync(admin, created.Candidate.Id);
        var previous = Assert.IsType<PreviousEmploymentInfo>(detail.PreviousEmployment);
        Assert.Equal(formerId, previous.Id);
        Assert.Equal(former.FullName, previous.FullName);
        Assert.Equal(former.EndDate, previous.EndDate);
    }

    [Fact]
    [Trait("AC", "AC-26.1")]
    public async Task A_candidate_with_no_ended_employment_has_no_previous_employment()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);

        Assert.Null((await CandidateDetailAsync(admin, created.Candidate.Id)).PreviousEmployment);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "AC-26.2")]
    [Trait("AC", "AC-26.18")]
    public async Task Creating_a_candidate_with_the_email_of_an_employed_employee_returns_409_under_email_and_creates_nothing(bool offboarding)
    {
        using var admin = await AdminAsync();
        var employee = offboarding ? await factory.NewOffboardingEmployeeAsync(admin) : await factory.NewEmployeeAsync(admin);
        var email = (await factory.EmployeeAsync(employee.Id)).Email;
        var before = (await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!.Count;
        var auditBefore = await factory.QueryAsync(db => db.AuditLogs.CountAsync());

        using var response = await PostCreateAsync(admin, email);

        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "email", EmployedMessage);
        Assert.Equal(before, (await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!.Count);
        Assert.Equal(auditBefore, await factory.QueryAsync(db => db.AuditLogs.CountAsync()));
    }

    [Fact]
    [Trait("AC", "AC-26.3")]
    [Trait("AC", "AC-26.6")]
    public async Task Activating_a_rehire_creates_a_new_employee_linked_both_ways_and_leaves_the_former_record_unchanged()
    {
        using var admin = await AdminAsync();
        var (formerId, email) = await FormerEmployeeAsync(admin);
        var formerBefore = await GetDetailAsync(admin, formerId);
        var formerAuditBefore = await factory.EmployeeAuditAllAsync(formerId);

        var (rehired, _, _) = await factory.ActivateWorkerAsync(admin, email);

        Assert.NotEqual(formerId, rehired.Id);
        Assert.Equal(formerId, (await factory.EmployeeAsync(rehired.Id)).PreviousEmployeeId);
        var newDetail = await GetDetailAsync(admin, rehired.Id);
        var rehireOf = Assert.IsType<CoreSuite.Modules.Hr.Features.Employees.EmployeeLink>(newDetail.RehireOf);
        Assert.Equal(formerId, rehireOf.Id);
        Assert.Equal(formerBefore.FullName, rehireOf.FullName);
        Assert.Equal(formerBefore.StartDate, rehireOf.StartDate);
        Assert.Equal(formerBefore.EndDate, rehireOf.EndDate);
        Assert.Null(newDetail.RehiredAs);
        var formerAfter = await GetDetailAsync(admin, formerId);
        var rehiredAs = Assert.IsType<CoreSuite.Modules.Hr.Features.Employees.EmployeeLink>(formerAfter.RehiredAs);
        Assert.Equal(rehired.Id, rehiredAs.Id);
        Assert.Equal(newDetail.FullName, rehiredAs.FullName);
        Assert.Null(formerAfter.RehireOf);
        Assert.Equal(formerBefore.UpdatedAt, formerAfter.UpdatedAt);
        Assert.Equal(formerBefore.LifecycleStatus, formerAfter.LifecycleStatus);
        Assert.Equal(formerAuditBefore.Count, (await factory.EmployeeAuditAllAsync(formerId)).Count);
    }

    [Fact]
    [Trait("AC", "AC-26.6")]
    public async Task A_first_employment_links_to_nothing()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

        var detail = await GetDetailAsync(admin, employee.Id);

        Assert.Null(detail.RehireOf);
        Assert.Null(detail.RehiredAs);
    }

    [Fact]
    [Trait("AC", "AC-26.3")]
    public async Task A_person_rehired_twice_links_each_record_to_the_one_before_and_previous_employment_is_the_latest()
    {
        using var admin = await AdminAsync();
        var (firstId, email) = await FormerEmployeeAsync(admin);
        var (second, _, _) = await factory.ActivateWorkerAsync(admin, email);
        await StartOffboardingOkAsync(admin, second.Id);
        await CompleteOffboardingOkAsync(admin, second.Id);
        var created = await CreateAsync(admin, email);

        var detail = await CandidateDetailAsync(admin, created.Candidate.Id);

        Assert.Equal(second.Id, detail.PreviousEmployment!.Id);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.ReadyForActivation);
        var third = await ActivateOkAsync(admin, created.Candidate.Id);
        Assert.Equal(second.Id, (await factory.EmployeeAsync(third.Id)).PreviousEmployeeId);
        Assert.Equal(firstId, (await factory.EmployeeAsync(second.Id)).PreviousEmployeeId);
        Assert.Equal(third.Id, (await GetDetailAsync(admin, second.Id)).RehiredAs!.Id);
        Assert.Equal(second.Id, (await GetDetailAsync(admin, firstId)).RehiredAs!.Id);
    }

    [Fact]
    [Trait("AC", "AC-26.1")]
    public async Task An_activated_rehire_candidate_still_shows_the_former_record_not_its_own_employee()
    {
        using var admin = await AdminAsync();
        var (formerId, email) = await FormerEmployeeAsync(admin);
        var (_, candidateId, _) = await factory.ActivateWorkerAsync(admin, email);

        // The candidate's own employee is never reported as "previous": only the ended record is.
        Assert.Equal(formerId, (await CandidateDetailAsync(admin, candidateId)).PreviousEmployment!.Id);
    }

    [Fact]
    [Trait("AC", "AC-26.4")]
    public async Task Activating_a_candidate_whose_email_is_held_by_an_employed_employee_returns_409_even_when_a_former_record_exists()
    {
        using var admin = await AdminAsync();
        var (_, email) = await FormerEmployeeAsync(admin);
        var created = await CreateAsync(admin, email);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.ReadyForActivation);
        // A newer employed holder, written past the candidate checks as a legacy row would be.
        var holder = await factory.NewEmployeeAsync(admin);
        await factory.QueryAsync(async db =>
        {
            var row = await db.Employees.SingleAsync(employee => employee.Id == holder.Id);
            row.UpdateProfile(
                row.FullName, email, row.PositionTitle,
                new CoreSuite.Modules.Hr.Employees.EmployeeProfile(
                    row.DateOfBirth, row.Phone, row.Address, row.EmergencyContactName, row.EmergencyContactPhone,
                    row.EmergencyContactRelationship, row.StartDate));
            return await db.SaveChangesAsync();
        });
        var auditBefore = await factory.AuditActionsAsync(created.Candidate.Id);

        using var response = await PostActivateAsync(admin, created.Candidate.Id);

        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "status", "An employee with this email already exists.");
        Assert.Empty(await factory.EmployeesOfAsync(created.Candidate.Id));
        Assert.Equal(auditBefore, await factory.AuditActionsAsync(created.Candidate.Id));
    }

    [Fact]
    [Trait("AC", "AC-26.5")]
    public async Task Two_activations_with_one_email_give_one_employee_and_one_409()
    {
        using var admin = await AdminAsync();
        var first = await CreateAsync(admin);
        var second = await CreateAsync(admin);
        await factory.MoveToAsync(first.Candidate.Id, CandidateStatus.ReadyForActivation);
        await factory.MoveToAsync(second.Candidate.Id, CandidateStatus.ReadyForActivation);
        // Two stored candidates of one address cannot be invited, so the second one's address is rewritten behind the handler's
        // back (ciphertext and blind index, as the backfill writes them): only the email lock separates the two activations.
        var protector = factory.Services.GetRequiredService<IFieldProtector>();
        var ciphertext = protector.Protect(first.Candidate.Email, $"hr.candidates.email|{second.Candidate.Id:D}");
        var fingerprint = protector.Fingerprint(first.Candidate.Email.Trim().ToLowerInvariant(), "email");
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.candidates SET email = {ciphertext}, email_fingerprint = {fingerprint} WHERE id = {second.Candidate.Id}"));

        var responses = await Task.WhenAll(PostActivateAsync(admin, first.Candidate.Id), PostActivateAsync(admin, second.Candidate.Id));

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    [Trait("AC", "AC-26.18")]
    public async Task Rehire_reads_and_writes_need_a_signed_in_admin_and_unknown_ids_are_404()
    {
        using var admin = await AdminAsync();
        using var anonymous = factory.CreateClient();
        var email = UniqueEmail("anon");

        using var create = await PostCreateAsync(anonymous, email);
        using var unknownCandidate = await admin.GetAsync($"{CandidatesUrl}/{Guid.NewGuid()}");
        using var unknownEmployee = await admin.GetAsync($"{EmployeesUrl}/{Guid.NewGuid()}");
        using var unknownActivation = await PostActivateAsync(admin, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownCandidate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownActivation.StatusCode);
        Assert.DoesNotContain(
            (await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!, candidate => candidate.Email == email);
    }
}
