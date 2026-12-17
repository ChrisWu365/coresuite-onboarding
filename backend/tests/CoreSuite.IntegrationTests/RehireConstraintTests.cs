using System.Net;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 26 backstops: the unique indexes behind the email lock and the rehire link, driven with rows written behind the handlers' backs.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class RehireConstraintTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private Task<(Guid Id, string Email)> FormerEmployeeAsync(HttpClient admin) => RehireTests.FormerEmployeeAsync(factory, admin);

    [Fact]
    [Trait("AC", "AC-26.5")]
    public async Task The_unique_index_allows_one_employed_row_per_email_but_any_number_of_inactive_ones()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail("index");
        var fingerprint = PersonFingerprint(email);
        var ids = new List<Guid>();
        try
        {
            await InsertEmployeeRowAsync(admin, fingerprint, "Inactive", null, ids);
            await InsertEmployeeRowAsync(admin, fingerprint, "Inactive", null, ids);
            await InsertEmployeeRowAsync(admin, fingerprint, "Active", null, ids);

            var exception = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => InsertEmployeeRowAsync(admin, fingerprint, "OffboardingInProgress", null, ids));

            Assert.Equal("ux_employees_email_fingerprint", exception.ConstraintName);
        }
        finally
        {
            await DeleteRowsAsync(ids);
        }
    }

    [Fact]
    [Trait("AC", "AC-26.20")]
    public async Task A_former_record_that_two_hires_race_to_link_gives_409_and_creates_no_second_employee()
    {
        using var admin = await AdminAsync();
        var (formerId, email) = await FormerEmployeeAsync(admin);
        var created = await CreateAsync(admin, email);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.ReadyForActivation);
        var strayCandidate = await CreateAsync(admin);
        var strayId = Guid.NewGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.OwnerTenantDb();
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            // The email lock makes this unreachable for two ordinary activations (they share the address, so the second sees
            // the first's employed row). This is the backstop: an uncommitted row, invisible to the handler, already links the
            // former record; with foreign-key triggers off it takes no lock the handler would wait on before its own insert.
            await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO hr.employees (id, tenant_id, candidate_id, full_name, email, position_title, lifecycle_status, previous_employee_id, created_at, updated_at)
                VALUES ({strayId}, {DefaultTenant.Id}, {strayCandidate.Candidate.Id}, 'Stray', 'x', 'Cook', 'Inactive', {formerId}, now(), now())
                """);

            var request = PostActivateAsync(admin, created.Candidate.Id);
            try
            {
                await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
                Assert.False(request.IsCompleted, "The activation finished although an uncommitted row held the unique index entry.");
            }
            finally
            {
                await transaction.CommitAsync();
            }

            using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
            await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "status", "This former employee has already been rehired.");
            Assert.Empty(await factory.EmployeesOfAsync(created.Candidate.Id));
            Assert.Equal(CandidateStatus.ReadyForActivation, (await factory.CandidateAsync(created.Candidate.Id)).Status);
        }
        finally
        {
            await DeleteRowsAsync([strayId]);
        }
    }

    [Fact]
    [Trait("AC", "AC-26.5")]
    public async Task An_employed_row_written_behind_the_handlers_back_makes_the_activation_answer_409()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.ReadyForActivation);
        var strayCandidate = await CreateAsync(admin);
        var strayId = Guid.NewGuid();
        var fingerprint = PersonFingerprint(created.Candidate.Email);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.OwnerTenantDb();
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            // Uncommitted and with foreign-key triggers off, the row is invisible to the handler's pre-check and takes no lock it
            // waits on; its insert then meets the unique index entry and waits until this transaction ends.
            await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO hr.employees (id, tenant_id, candidate_id, full_name, email, position_title, lifecycle_status, email_fingerprint, created_at, updated_at)
                VALUES ({strayId}, {DefaultTenant.Id}, {strayCandidate.Candidate.Id}, 'Stray', 'x', 'Cook', 'Active', {fingerprint}, now(), now())
                """);

            var request = PostActivateAsync(admin, created.Candidate.Id);
            try
            {
                await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
                Assert.False(request.IsCompleted, "The activation finished although an uncommitted row held the unique index entry.");
            }
            finally
            {
                await transaction.CommitAsync();
            }

            using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
            await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "status", "An employee with this email already exists.");
            Assert.Empty(await factory.EmployeesOfAsync(created.Candidate.Id));
        }
        finally
        {
            await DeleteRowsAsync([strayId]);
        }
    }

    private string PersonFingerprint(string email) =>
        factory.Services.GetRequiredService<CoreSuite.SharedKernel.IFieldProtector>().Fingerprint(email.Trim().ToLowerInvariant(), "email");

    private async Task InsertEmployeeRowAsync(HttpClient admin, string fingerprint, string status, Guid? previous, List<Guid> ids)
    {
        var candidateId = (await CreateAsync(admin)).Candidate.Id;
        var id = Guid.NewGuid();
        ids.Add(id);
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO hr.employees (id, tenant_id, candidate_id, full_name, email, position_title, lifecycle_status, previous_employee_id, email_fingerprint, created_at, updated_at)
            VALUES ({id}, {DefaultTenant.Id}, {candidateId}, 'Index', 'x', 'Cook', {status}, {previous}, {fingerprint}, now(), now())
            """));
    }

    private Task<int> DeleteRowsAsync(IEnumerable<Guid> ids) =>
        factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"DELETE FROM hr.employees WHERE id = ANY({ids.ToArray()})"));
}
