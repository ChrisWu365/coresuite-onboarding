using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees.Import;
using static CoreSuite.IntegrationTests.EmployeeImportKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What happens to people who are already known, and which rule wins when several fit.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeImportPeopleTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<Guid> InviteAsync(HttpClient admin, string email, bool closed = false)
    {
        var id = (await CandidatesApiTests.CreateAsync(admin, email: email)).Candidate.Id;
        if (closed)
        {
            await factory.MoveToAsync(id, CandidateStatus.Closed);
        }

        return id;
    }

    [Fact]
    [Trait("AC", "AC-54.10"), Trait("AC", "AC-54.15")]
    public async Task A_current_employee_is_skipped_unchecked_and_unchanged()
    {
        using var admin = await AdminAsync();
        var known = new ImportPerson();
        await ImportOkAsync(admin, Book(known));
        var before = await factory.ImportedAsync(known);
        var again = known with { Email = $"  {known.Email!.ToUpperInvariant()} ", Name = "Somebody Else", Start = "nonsense", Site = "Elsewhere" };

        var preview = await PreviewOkAsync(admin, Book(again, again, new ImportPerson()));

        Assert.Equal((1, 2, 0), (preview.ToImport, preview.Skipped, preview.WithErrors));
        Assert.All(preview.Rows.Take(2), row =>
        {
            Assert.Equal((ImportOutcome.AlreadyEmployed, before.Id), (row.Outcome, row.ExistingEmployeeId!.Value));
            Assert.Empty(row.Problems);
        });
        Assert.Empty(preview.NewSites);
        var result = await ImportOkAsync(admin, Book(again, new ImportPerson()));
        Assert.Equal((1, 1), (result.Imported, result.Skipped));
        Assert.Equal((before.FullName, before.UpdatedAt), ((await factory.ImportedAsync(known)).FullName, (await factory.ImportedAsync(known)).UpdatedAt));
    }

    [Fact]
    [Trait("AC", "AC-54.11")]
    public async Task A_former_employee_is_skipped_also_when_the_file_names_them_twice()
    {
        using var admin = await AdminAsync();
        var former = await factory.NewInactiveEmployeeAsync(admin);
        var row = new ImportPerson { Email = former.Email };

        var preview = await PreviewOkAsync(admin, Book(row, row));

        Assert.All(preview.Rows, found =>
        {
            Assert.Equal((ImportOutcome.FormerEmployee, former.Id), (found.Outcome, found.ExistingEmployeeId!.Value));
            Assert.Empty(found.Problems);
        });
    }

    // The person came back (once or twice) and changed their email since: the old address still names them.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [Trait("AC", "AC-54.10"), Trait("AC", "AC-54.11")]
    public async Task A_former_email_of_someone_rehired_since_is_the_current_employee_and_of_nobody_employed_the_former_one(int steps)
    {
        using var admin = await AdminAsync();
        var former = await factory.NewInactiveEmployeeAsync(admin);
        var row = new ImportPerson { Email = former.Email };
        var (email, current) = (former.Email, former.Id);
        for (var step = 0; step < steps; step++)
        {
            if (step > 0)
            {
                await EmployeeOffboardingKit.StartOffboardingOkAsync(admin, current);
                await EmployeeOffboardingKit.CompleteOffboardingOkAsync(admin, current);
            }

            current = (await factory.ActivateWorkerAsync(admin, email)).Employee.Id;
            email = await ChangeEmailAsync(admin, current);
        }

        var employed = Assert.Single((await PreviewOkAsync(admin, Book(row))).Rows);
        // The old address invited again changes nothing: the person works here (AC-54.10 comes first).
        await InviteAsync(admin, former.Email);
        var invited = Assert.Single((await PreviewOkAsync(admin, Book(row))).Rows);

        Assert.Equal((ImportOutcome.AlreadyEmployed, current), (employed.Outcome, employed.ExistingEmployeeId!.Value));
        Assert.Equal((ImportOutcome.AlreadyEmployed, current), (invited.Outcome, invited.ExistingEmployeeId!.Value));
    }

    [Fact]
    [Trait("AC", "AC-54.11")]
    public async Task A_former_email_of_someone_who_left_again_stays_a_former_employee()
    {
        using var admin = await AdminAsync();
        var former = await factory.NewInactiveEmployeeAsync(admin);
        var again = (await factory.ActivateWorkerAsync(admin, former.Email)).Employee.Id;
        await ChangeEmailAsync(admin, again);
        await EmployeeOffboardingKit.StartOffboardingOkAsync(admin, again);
        await EmployeeOffboardingKit.CompleteOffboardingOkAsync(admin, again);

        var found = Assert.Single((await PreviewOkAsync(admin, Book(new ImportPerson { Email = former.Email }))).Rows);

        Assert.Equal((ImportOutcome.FormerEmployee, former.Id), (found.Outcome, found.ExistingEmployeeId!.Value));
    }

    // Through the employee page, with no start date so that an offboarding can follow today.
    private static async Task<string> ChangeEmailAsync(HttpClient admin, Guid id)
    {
        var update = EmployeeTestKit.ValidUpdate();
        update["startDate"] = null;
        using var response = await EmployeeTestKit.PutAsync(admin, id, update);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (string)update["email"]!;
    }

    [Fact]
    [Trait("AC", "AC-54.12")]
    public async Task An_open_candidate_is_an_error_before_the_former_and_the_duplicate_rules_and_a_closed_one_does_not_matter()
    {
        using var admin = await AdminAsync();
        var former = await factory.NewInactiveEmployeeAsync(admin);
        await InviteAsync(admin, former.Email);
        var open = new ImportPerson();
        await InviteAsync(admin, open.Email!);
        var closed = new ImportPerson();
        await InviteAsync(admin, closed.Email!, closed: true);

        var preview = await PreviewOkAsync(admin, Book(new ImportPerson { Email = former.Email }, open, open, closed));

        Assert.All(preview.Rows.Take(3), row =>
        {
            Assert.Equal(ImportOutcome.Error, row.Outcome);
            var problem = Assert.Single(row.Problems, item => !item.IsWarning);
            Assert.Equal(ImportColumn.Email, problem.Column);
            Assert.Contains("being onboarded", problem.Message);
        });
        Assert.Equal(ImportOutcome.Import, preview.Rows[3].Outcome);
    }

    [Fact]
    [Trait("AC", "AC-54.10")]
    public async Task A_current_employee_wins_over_an_open_candidate_with_the_same_email()
    {
        using var admin = await AdminAsync();
        var person = new ImportPerson();
        await InviteAsync(admin, person.Email!);
        await factory.QueryAsync(async db =>
        {
            var profile = new EmployeeProfile(null, null, null, null, null, null, new DateOnly(2024, 1, 1));
            db.Employees.Add(Employee.Import(Unique("Both"), person.Email!, "Cleaner", profile, NzToday()));
            return await db.SaveChangesAsync();
        });

        var row = Assert.Single((await PreviewOkAsync(admin, Book(person))).Rows);

        Assert.Equal(ImportOutcome.AlreadyEmployed, row.Outcome);
    }

    [Fact]
    [Trait("AC", "AC-54.13")]
    public async Task The_same_email_twice_is_an_error_on_every_row_naming_the_others_and_a_missing_email_comes_first()
    {
        using var admin = await AdminAsync();
        var email = $"twice-{Guid.NewGuid():N}@example.com";

        var preview = await PreviewOkAsync(admin, Book(
            new ImportPerson { Email = email }, new ImportPerson { Email = null },
            new ImportPerson { Email = email.ToUpperInvariant() }, new ImportPerson { Email = $" {email} ", Position = null }));

        Assert.All(preview.Rows, row => Assert.Equal(ImportOutcome.Error, row.Outcome));
        Assert.Equal("The same email is in rows 4 and 5.", Assert.Single(preview.Rows[0].Problems).Message);
        Assert.Equal("Email is required.", Assert.Single(preview.Rows[1].Problems).Message);
        Assert.Equal("The same email is in rows 2 and 5.", Assert.Single(preview.Rows[2].Problems).Message);
        Assert.Contains(preview.Rows[3].Problems, problem => problem.Message == "The same email is in rows 2 and 4.");
        Assert.Equal(2, preview.Rows[3].Problems.Count);
    }

    [Fact]
    [Trait("AC", "AC-54.13")]
    public async Task A_duplicate_email_names_at_most_10_other_rows()
    {
        using var admin = await AdminAsync();
        var email = $"many-{Guid.NewGuid():N}@example.com";

        var preview = await PreviewOkAsync(admin, Book([.. Enumerable.Range(0, 13).Select(_ => new ImportPerson { Email = email })]));

        Assert.Equal(
            "The same email is in rows 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 and 2 more.", Assert.Single(preview.Rows[0].Problems).Message);
        Assert.Equal(
            "The same email is in rows 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 and 2 more.", Assert.Single(preview.Rows[12].Problems).Message);
    }

    // No request can write a cycle of returns, but the lookup must end on one rather than run until the statement is cancelled.
    [Fact]
    [Trait("AC", "AC-54.11")]
    public async Task A_cycle_of_previous_records_does_not_keep_the_lookup_running()
    {
        using var admin = await AdminAsync();
        var first = await factory.NewInactiveEmployeeAsync(admin);
        var second = await factory.NewInactiveEmployeeAsync(admin);
        await using (var cycle = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString,
            $"UPDATE hr.employees SET previous_employee_id = '{second.Id}' WHERE id = '{first.Id}'; "
            + $"UPDATE hr.employees SET previous_employee_id = '{first.Id}' WHERE id = '{second.Id}'"))
        {
            await cycle.ReleaseAsync();
        }

        var row = Assert.Single((await PreviewOkAsync(admin, Book(new ImportPerson { Email = first.Email }))).Rows);

        Assert.Equal(ImportOutcome.FormerEmployee, row.Outcome);
    }

    [Fact]
    [Trait("AC", "AC-54.14")]
    public async Task The_same_name_with_another_email_is_a_warning()
    {
        using var admin = await AdminAsync();
        var known = new ImportPerson();
        await ImportOkAsync(admin, Book(known));
        var leaver = new ImportPerson();
        await ImportOkAsync(admin, Book(leaver));
        var former = await factory.ImportedAsync(leaver);
        await EmployeeOffboardingKit.StartOffboardingOkAsync(admin, former.Id);
        await EmployeeOffboardingKit.CompleteOffboardingOkAsync(admin, former.Id);
        var twice = Unique("Twin");

        var preview = await PreviewOkAsync(admin, Book(
            new ImportPerson { Name = known.Name!.ToUpperInvariant() }, new ImportPerson { Name = twice },
            new ImportPerson { Name = twice }, new ImportPerson { Name = former.FullName }));

        Assert.Equal(4, preview.ToImport);
        Assert.All(preview.Rows.Take(3), row =>
        {
            var warning = Assert.Single(row.Problems);
            Assert.True(warning.IsWarning);
            Assert.Equal(ImportColumn.FullName, warning.Column);
            Assert.Contains("may be the same person", warning.Message);
        });
        Assert.Empty(preview.Rows[3].Problems);
    }
}
