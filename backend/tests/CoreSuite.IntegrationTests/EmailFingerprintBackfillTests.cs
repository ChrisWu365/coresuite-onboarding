using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The startup backfill of email fingerprints for rows that predate the column.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmailFingerprintBackfillTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private string Expected(string email) =>
        factory.Services.GetRequiredService<IFieldProtector>().Fingerprint(email.Trim().ToLowerInvariant(), "email");

    private Task<string> RowStateAsync(string table, Guid id) => factory.QueryAsync(db => table == "candidates"
        ? db.Database.SqlQuery<string>($"SELECT xmin::text || '|' || updated_at::text AS \"Value\" FROM hr.candidates WHERE id = {id}").SingleAsync()
        : db.Database.SqlQuery<string>($"SELECT xmin::text || '|' || updated_at::text AS \"Value\" FROM hr.employees WHERE id = {id}").SingleAsync());

    [Fact]
    [Trait("AC", "AC-03.33")]
    public async Task Rows_without_a_fingerprint_are_filled_and_a_second_run_changes_nothing()
    {
        using var admin = await AdminAsync();
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Approved);
        var employee = await ConvertAsync(admin, candidateId);
        var email = (await factory.CandidateAsync(candidateId)).Email;
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.candidates SET email_fingerprint = NULL WHERE id = {candidateId}; UPDATE hr.employees SET email_fingerprint = NULL WHERE id = {employee.Id}"));
        Assert.Equal("<null>", await EmailFingerprintTests.FingerprintOfAsync(factory, "candidates", candidateId));

        await factory.Services.InitializeHrModuleAsync();

        Assert.Equal(Expected(email), await EmailFingerprintTests.FingerprintOfAsync(factory, "candidates", candidateId));
        Assert.Equal(Expected(email), await EmailFingerprintTests.FingerprintOfAsync(factory, "employees", employee.Id));
        var candidateState = await RowStateAsync("candidates", candidateId);
        var employeeState = await RowStateAsync("employees", employee.Id);

        await factory.Services.InitializeHrModuleAsync();

        Assert.Equal(candidateState, await RowStateAsync("candidates", candidateId));
        Assert.Equal(employeeState, await RowStateAsync("employees", employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-03.33")]
    public async Task Duplicate_employee_emails_stop_startup_and_name_the_employee_ids_not_the_email()
    {
        using var admin = await AdminAsync();
        var (firstCandidate, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Draft);
        var (secondCandidate, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Draft);
        var email = UniqueEmail("clash");
        var protector = factory.Services.GetRequiredService<IFieldProtector>();
        var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var candidates = new[] { firstCandidate, secondCandidate };
        for (var i = 0; i < ids.Length; i++)
        {
            // Rows from before the unique index: the same address, no fingerprint yet.
            var ciphertext = protector.Protect(email, $"hr.employees.email|{ids[i]:D}");
            await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO hr.employees (id, candidate_id, full_name, email, position_title, lifecycle_status, created_at, updated_at)
                VALUES ({ids[i]}, {candidates[i]}, 'Clash', {ciphertext}, 'Site Manager', 'OnboardingInProgress', now(), now())
                """));
        }

        try
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => factory.Services.InitializeHrModuleAsync());

            Assert.Contains(ids[0].ToString(), exception.Message);
            Assert.Contains(ids[1].ToString(), exception.Message);
            Assert.DoesNotContain(email, exception.Message);
        }
        finally
        {
            // The database is shared: later tests (and their startup runs) must not see the clashing rows.
            await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"DELETE FROM hr.employees WHERE id IN ({ids[0]}, {ids[1]})"));
        }
    }
}
