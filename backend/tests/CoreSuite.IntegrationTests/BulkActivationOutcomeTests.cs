using System.Net;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using Npgsql;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the check and the activation say about each person (AC-62.7, 62.8, 62.10, 62.17).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class BulkActivationOutcomeTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-62.6")]
    [Trait("AC", "AC-62.7")]
    [Trait("AC", "AC-62.8")]
    public async Task The_check_names_every_outcome_saves_nothing_and_the_activation_decides_the_same()
    {
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        await factory.PeopleAsync(new Person("Employed Person", Email: "taken@example.com"));
        var ids = await factory.SeedReadyAsync(
            new("Ann Ready"), new("Bea Review", Status: CandidateStatus.PendingReview), new("Cal Visa", VisaExpiry: NzToday().AddDays(-1)),
            new("Dee Taken", "taken@example.com"), new("Eve Done"), new("Fay Twin", "twin@example.com"), new("Gus Twin", "twin@example.com"));
        await ActivationKit.ActivateOkAsync(company.Admin, ids[4]);
        var unknown = Guid.NewGuid();

        var check = await company.Admin.CheckAsync([.. ids.Reverse(), unknown]);

        Assert.Equal([.. ids, unknown], check.People.Select(person => person.CandidateId));
        Assert.Equal(
            [
                ActivationOutcome.Done, ActivationOutcome.NotReady, ActivationOutcome.VisaExpired, ActivationOutcome.EmailTaken,
                ActivationOutcome.AlreadyActivated, ActivationOutcome.Done, ActivationOutcome.SameEmail, ActivationOutcome.NotFound,
            ],
            check.Outcomes());
        Assert.Equal((2, 0), (check.DoneCount, check.EmailCount));
        Assert.Equal((string?)null, check.People[^1].FullName);
        Assert.Equal("Ann Ready", check.People[0].FullName);
        Assert.Single(await factory.EmployeesFromAsync(ids));

        var done = await company.Admin.ActivateAllAsync([unknown, .. ids]);

        Assert.Equal([unknown, .. ids], done.People.Select(person => person.CandidateId));
        // The same rules: only the second twin reads differently, because the first is an employee by now.
        Assert.Equal(
            [
                ActivationOutcome.NotFound, ActivationOutcome.Done, ActivationOutcome.NotReady, ActivationOutcome.VisaExpired,
                ActivationOutcome.EmailTaken, ActivationOutcome.AlreadyActivated, ActivationOutcome.Done, ActivationOutcome.EmailTaken,
            ],
            done.Outcomes());
        Assert.Equal(2, done.DoneCount);
        Assert.Equal([null, "Ann Ready", "Bea Review"], done.People.Take(3).Select(person => person.FullName));
        Assert.Equal(3, (await factory.EmployeesFromAsync(ids)).Count);
    }

    [Fact]
    [Trait("AC", "AC-62.8")]
    public async Task The_first_by_name_who_can_be_activated_takes_the_address()
    {
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        var ids = await factory.SeedReadyAsync(
            new("Abe Expired", "one@example.com", NzToday().AddDays(-1)), new("Zed Ready", "one@example.com"));

        var check = await company.Admin.CheckAsync(ids);
        var done = await company.Admin.ActivateAllAsync(ids[1]);

        Assert.Equal([ActivationOutcome.VisaExpired, ActivationOutcome.Done], check.Outcomes());
        Assert.Equal([ActivationOutcome.Done], done.Outcomes());
    }

    [Fact]
    [Trait("AC", "AC-62.10")]
    public async Task A_former_record_continued_meanwhile_is_already_rehired()
    {
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        var ids = await factory.SeedReadyAsync(new("Ria Returns"), new("Sam Second"));
        var thrown = false;
        factory.ActivationFaults.BeforeCommand = text =>
        {
            if (thrown || !text.Contains("INSERT INTO hr.employees", StringComparison.Ordinal))
            {
                return Task.CompletedTask;
            }

            thrown = true;
            throw new PostgresException(
                "duplicate", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: "ux_employees_previous_employee_id");
        };
        try
        {
            var done = await company.Admin.ActivateAllAsync(ids);

            Assert.Equal([ActivationOutcome.AlreadyRehired, ActivationOutcome.Done], done.Outcomes());
            Assert.Equal(ids[1], Assert.Single(await factory.EmployeesFromAsync(ids)).CandidateId);
        }
        finally
        {
            factory.ActivationFaults.Reset();
        }
    }

    [Fact]
    [Trait("AC", "AC-62.7")]
    public async Task A_candidate_of_another_company_is_not_found_and_has_no_name()
    {
        using var other = await factory.CompanyAsync();
        Guid[] theirs;
        using (other.Enter())
        {
            theirs = await factory.SeedReadyAsync(new ReadyPerson("Their Person"));
        }

        using var company = await factory.CompanyAsync();

        var check = await company.Admin.CheckAsync(theirs);
        var done = await company.Admin.ActivateAllAsync(theirs);

        Assert.Equal(new BulkActivationPerson(theirs[0], null, ActivationOutcome.NotFound), Assert.Single(check.People));
        Assert.Equal(new BulkActivationPerson(theirs[0], null, ActivationOutcome.NotFound), Assert.Single(done.People));
        using (other.Enter())
        {
            Assert.Empty(await factory.EmployeesFromAsync(theirs));
        }
    }

    [Fact]
    [Trait("AC", "AC-62.17")]
    public async Task The_limits_are_1_to_500_for_a_check_and_1_to_25_for_an_activation()
    {
        using var company = await factory.CompanyAsync();
        static Guid[] Ids(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];

        foreach (var (ids, validateOnly) in new (Guid[]?, bool)[] { (null, true), ([], true), ([], false), (Ids(501), true), (Ids(26), false) })
        {
            using var refused = await company.Admin.PostActivationAsync(ids, validateOnly);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Contains("candidateIds", await refused.Content.ReadAsStringAsync());
        }

        var full = Ids(500);
        Assert.Equal(500, (await company.Admin.CheckAsync([.. full, .. full])).People.Count);
        var part = Ids(25);
        Assert.Equal(25, (await company.Admin.ActivateAllAsync([.. part, .. part])).People.Count);
    }
}
