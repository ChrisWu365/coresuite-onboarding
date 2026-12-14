using System.Globalization;
using System.Net.Http.Json;
using System.Net;
using CoreSuite.Modules.Hr.Candidates;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Changing an employee's email keeps one email, one person (AC-03.33).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeEmailUpdateTests(ApiFactory factory)
{
    private const string TakenMessage = "Another employee or candidate with this email already exists.";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static Task<HttpResponseMessage> PutEmailAsync(HttpClient admin, Guid id, string email)
    {
        var body = ValidUpdate();
        body["email"] = email;
        return PutAsync(admin, id, body);
    }

    private async Task<string> EmailOfAsync(Guid employeeId) => (await factory.EmployeeAsync(employeeId)).Email;

    [Theory]
    [InlineData("{0}")]
    [InlineData("  {0}  ")]
    [Trait("AC", "AC-03.33")]
    [Trait("AC", "AC-26.9")]
    public async Task Changing_the_email_to_another_employees_returns_409_under_email_and_changes_nothing(string pattern)
    {
        using var admin = await AdminAsync();
        var holder = await factory.NewEmployeeAsync(admin);
        var other = await factory.NewEmployeeAsync(admin);
        var before = await EmailOfAsync(other.Id);

        using var response = await PutEmailAsync(admin, other.Id, string.Format(CultureInfo.InvariantCulture, pattern, (await EmailOfAsync(holder.Id)).ToUpperInvariant()));

        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "email", TakenMessage);
        Assert.Equal(before, await EmailOfAsync(other.Id));
        Assert.Empty(await factory.EmployeeAuditAsync(other.Id));
    }

    [Fact]
    [Trait("AC", "AC-03.33")]
    [Trait("AC", "AC-26.9")]
    public async Task Changing_the_email_to_a_non_rejected_candidates_returns_409_but_a_rejected_ones_is_free()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var open = await CreateAsync(admin);
        var rejected = await CreateAsync(admin);
        await factory.MoveToAsync(rejected.Candidate.Id, CandidateStatus.Rejected);

        using var blocked = await PutEmailAsync(admin, employee.Id, open.Candidate.Email.ToUpperInvariant());
        using var free = await PutEmailAsync(admin, employee.Id, rejected.Candidate.Email);

        await AssertFieldErrorAsync(blocked, HttpStatusCode.Conflict, "email", TakenMessage);
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
        Assert.Equal(rejected.Candidate.Email, await EmailOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-26.7")]
    [Trait("AC", "AC-26.9")]
    public async Task An_activated_candidates_old_email_is_free_for_another_employee_once_its_employee_has_moved_away()
    {
        using var admin = await AdminAsync();
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        var oldEmail = (await factory.CandidateAsync(candidateId)).Email;
        var mover = await ActivateOkAsync(admin, candidateId);
        var other = await factory.NewEmployeeAsync(admin);
        using var away = await PutEmailAsync(admin, mover.Id, UniqueEmail("away"));

        // The source candidate still stores the old address but is activated, so it no longer counts.
        using var taken = await PutEmailAsync(admin, other.Id, oldEmail);

        Assert.Equal(HttpStatusCode.OK, away.StatusCode);
        Assert.Equal(HttpStatusCode.OK, taken.StatusCode);
        Assert.Equal(oldEmail, await EmailOfAsync(other.Id));
    }

    [Fact]
    [Trait("AC", "AC-26.8")]
    public async Task After_an_email_change_the_old_address_can_be_invited_again()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var oldEmail = await EmailOfAsync(employee.Id);
        using var away = await PutEmailAsync(admin, employee.Id, UniqueEmail("away"));

        var created = await CreateAsync(admin, oldEmail);

        Assert.Equal(HttpStatusCode.OK, away.StatusCode);
        Assert.Equal(oldEmail, created.Candidate.Email);
    }

    [Fact]
    [Trait("AC", "AC-26.9")]
    public async Task Changing_the_email_to_an_address_held_only_by_an_inactive_employee_is_allowed()
    {
        using var admin = await AdminAsync();
        var former = await factory.NewInactiveEmployeeAsync(admin);
        var formerEmail = await EmailOfAsync(former.Id);
        var employee = await factory.NewEmployeeAsync(admin);

        using var response = await PutEmailAsync(admin, employee.Id, formerEmail);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(formerEmail, await EmailOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-03.33")]
    public async Task The_employees_own_source_candidate_does_not_block_its_email()
    {
        using var admin = await AdminAsync();
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        var sourceEmail = (await factory.CandidateAsync(candidateId)).Email;
        var employee = await ActivateOkAsync(admin, candidateId);

        using var away = await PutEmailAsync(admin, employee.Id, $"moved-{Guid.NewGuid():N}@example.com");
        // The approved source candidate still carries the old address, which is this employee's own history.
        using var back = await PutEmailAsync(admin, employee.Id, sourceEmail);

        Assert.Equal(HttpStatusCode.OK, away.StatusCode);
        Assert.Equal(HttpStatusCode.OK, back.StatusCode);
        Assert.Equal(sourceEmail, await EmailOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-03.33")]
    public async Task Saving_with_the_same_email_in_other_case_is_not_a_conflict()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var email = await EmailOfAsync(employee.Id);

        using var response = await PutEmailAsync(admin, employee.Id, $" {email.ToUpperInvariant()} ");

        // The employee's own row (and its source candidate) hold this address: unchanged means no check at all.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-03.33")]
    public async Task Simultaneous_changes_of_different_employees_to_one_email_give_one_200_and_the_rest_409()
    {
        using var admin = await AdminAsync();
        var employees = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            employees.Add((await factory.NewEmployeeAsync(admin)).Id);
        }

        var email = UniqueEmail("race");
        var responses = await Task.WhenAll(employees.Select(id => PutEmailAsync(admin, id, email)));

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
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
    [Trait("AC", "AC-03.33")]
    public async Task A_candidate_created_while_an_employee_takes_the_email_gives_one_winner()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var email = UniqueEmail("cross");

        // The rule spans two tables, so the lock (not one unique index) is what makes exactly one of these win.
        var update = PutEmailAsync(admin, employee.Id, email);
        var create = admin.PostAsJsonAsync(CandidatesUrl, new { fullName = "Jane Doe", email, positionTitle = "Cook", payRate = 25.5m, startDate = CandidatesApiTests.FutureStartDate, sendEmail = false });
        var responses = await Task.WhenAll(update, create);

        try
        {
            Assert.Equal(1, responses.Count(response => response.IsSuccessStatusCode));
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
}
