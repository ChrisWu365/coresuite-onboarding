using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>One email, one person: candidates and employed people may not share an address (rejected candidates, activated candidates and ended employees excepted).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateDuplicateEmailTests(ApiFactory factory)
{
    private const string DuplicateMessage = "A candidate or employee with this email already exists.";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static Task<HttpResponseMessage> PostCreateAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync(CandidatesUrl, new { fullName = "Jane Doe", email, positionTitle = "Cook", payRate = 25.5m, startDate = CandidatesApiTests.FutureStartDate, sendEmail = false });

    [Theory]
    [InlineData("{0}")]
    [InlineData("{0}  ")]
    [InlineData("  {0}")]
    [Trait("AC", "AC-02.36")]
    public async Task Creating_a_candidate_with_the_email_of_an_open_candidate_returns_409_under_email_and_creates_nothing(string pattern)
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail("Mixed.Case");
        var first = await CreateAsync(admin, email);

        // Case and surrounding whitespace do not make a different address.
        using var response = await PostCreateAsync(admin, string.Format(CultureInfo.InvariantCulture, pattern, email.ToUpperInvariant()));

        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "email", DuplicateMessage);
        var candidates = await admin.GetFromJsonAsync<List<CoreSuite.Modules.Hr.Features.Candidates.CandidateSummary>>(CandidatesUrl);
        Assert.Single(candidates!, candidate => candidate.Id == first.Candidate.Id);
        Assert.Equal(1, candidates!.Count(candidate => candidate.Email.Equals(email, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    [Trait("AC", "AC-02.36")]
    [Trait("AC", "AC-26.2")]
    public async Task Creating_a_candidate_with_the_email_of_an_employed_employee_says_the_person_is_still_employed()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var email = (await factory.EmployeeAsync(employee.Id)).Email;

        using var response = await PostCreateAsync(admin, email);

        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "email", "This person is still employed. Complete their offboarding first.");
    }

    [Fact]
    [Trait("AC", "AC-26.7")]
    [Trait("AC", "AC-26.8")]
    public async Task An_activated_candidates_stored_email_no_longer_blocks_once_the_employee_has_moved_to_another_address()
    {
        using var admin = await AdminAsync();
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        var oldEmail = (await factory.CandidateAsync(candidateId)).Email;
        var employee = await ActivateOkAsync(admin, candidateId);
        await factory.QueryAsync(async db =>
        {
            var row = await db.Employees.SingleAsync(e => e.Id == employee.Id);
            row.UpdateProfile(
                row.FullName, UniqueEmail("moved"), row.PositionTitle,
                new EmployeeProfile(
                    row.DateOfBirth, row.Phone, row.Address, row.EmergencyContactName, row.EmergencyContactPhone,
                    row.EmergencyContactRelationship, row.StartDate));
            return await db.SaveChangesAsync();
        });

        using var response = await PostCreateAsync(admin, oldEmail);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(oldEmail, (await factory.CandidateAsync(candidateId)).Email);
    }

    [Fact]
    [Trait("AC", "AC-02.36")]
    public async Task A_rejected_candidates_email_may_be_used_again_but_an_approved_ones_may_not()
    {
        using var admin = await AdminAsync();
        var rejected = await CreateAsync(admin);
        await factory.MoveToAsync(rejected.Candidate.Id, CandidateStatus.Rejected);
        var approved = await CreateAsync(admin);
        await factory.MoveToAsync(approved.Candidate.Id, CandidateStatus.ReadyForActivation);

        using var again = await PostCreateAsync(admin, rejected.Candidate.Email);
        using var blocked = await PostCreateAsync(admin, approved.Candidate.Email);

        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-02.36")]
    [Trait("AC", "AC-26.5")]
    public async Task Two_simultaneous_creates_with_one_email_give_one_201_and_one_409()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail("race");

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PostCreateAsync(admin, email)));

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
            Assert.Equal(3, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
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
    [Trait("AC", "AC-02.37")]
    [Trait("AC", "AC-17.10")]
    [Trait("AC", "AC-26.4")]
    public async Task Activating_a_candidate_whose_email_belongs_to_an_employee_returns_409_under_status_and_creates_no_employee()
    {
        using var admin = await AdminAsync();
        var candidate = await CreateAsync(admin);
        await factory.MoveToAsync(candidate.Candidate.Id, CandidateStatus.ReadyForActivation);
        // The employee gets the candidate's email past the rule (AC-03.33 now refuses it through the API), as a row
        // from before the rule would have it.
        var other = await factory.NewEmployeeAsync(admin);
        await factory.QueryAsync(async db =>
        {
            var row = await db.Employees.SingleAsync(employee => employee.Id == other.Id);
            row.UpdateProfile(
                row.FullName, candidate.Candidate.Email, row.PositionTitle,
                new EmployeeProfile(
                    row.DateOfBirth, row.Phone, row.Address, row.EmergencyContactName, row.EmergencyContactPhone,
                    row.EmergencyContactRelationship, row.StartDate));
            return await db.SaveChangesAsync();
        });

        var auditBefore = await factory.AuditActionsAsync(candidate.Candidate.Id);

        using var response = await PostActivateAsync(admin, candidate.Candidate.Id);

        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "status", "An employee with this email already exists.");
        Assert.Equal(auditBefore, await factory.AuditActionsAsync(candidate.Candidate.Id));
        Assert.DoesNotContain(CandidateAuditActions.Activated, await factory.AuditActionsAsync(candidate.Candidate.Id));
        Assert.Empty(await factory.EmployeesOfAsync(candidate.Candidate.Id));
        Assert.Null((await factory.CandidateAsync(candidate.Candidate.Id)).ConvertedEmployeeId);
        Assert.Equal(CandidateStatus.ReadyForActivation, (await factory.CandidateAsync(candidate.Candidate.Id)).Status);
    }
}
