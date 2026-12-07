using System.Net;
using System.Security.Cryptography;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Who may convert, what two simultaneous conversions do, and how the employee's email is stored.</summary>
[Collection(SharedApiDefinition.Name)]
public class CandidateConversionGuardTests(ApiFactory factory)
{
    private const int Rounds = 5;

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private Task<Employee> EmployeeAsync(Guid id) =>
        factory.QueryAsync(db => db.Employees.AsNoTracking().SingleAsync(employee => employee.Id == id));

    private Task<string> RawEmailAsync(Guid employeeId) => factory.QueryAsync(db => db.Database
        .SqlQuery<string>($"""SELECT email AS "Value" FROM hr.employees WHERE id = {employeeId}""").SingleAsync());

    private Task<int> SetRawEmailAsync(Guid employeeId, string ciphertext) => factory.QueryAsync(db =>
        db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET email = {ciphertext} WHERE id = {employeeId}"));

    private async Task AssertRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);

        using var response = await PostConvertAsync(client, id);

        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(await factory.EmployeesOfAsync(id));
        Assert.Null((await factory.CandidateAsync(id)).ConvertedEmployeeId);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Fact]
    public async Task An_unauthenticated_request_returns_401_and_converts_nothing()
    {
        using var client = factory.CreateClient();

        await AssertRefusedAsync(client, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_user_without_the_admin_role_gets_403_and_converts_nothing()
    {
        using var client = await factory.CreateStaffClientAsync();

        await AssertRefusedAsync(client, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Two_conversions_at_the_same_moment_create_exactly_one_employee()
    {
        using var admin = await AdminAsync();
        using var secondAdmin = await AdminAsync();
        // Repeated because the order of two simultaneous requests is not ours to choose.
        for (var round = 0; round < Rounds; round++)
        {
            var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
            using var upload = await PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.SignedContracts);

            var converting = PostConvertAsync(admin, id);
            var alsoConverting = PostConvertAsync(secondAdmin, id);
            using var first = await converting;
            using var second = await alsoConverting;

            Assert.Equal(
                [HttpStatusCode.Created, HttpStatusCode.Conflict],
                new[] { first.StatusCode, second.StatusCode }.Order());
            var refused = first.StatusCode == HttpStatusCode.Conflict ? first : second;
            await AssertFieldErrorAsync(
                refused, HttpStatusCode.Conflict, "status", "The candidate has already been converted to an employee.");
            var employee = Assert.Single(await factory.EmployeesOfAsync(id));
            Assert.Equal(employee.Id, (await factory.CandidateAsync(id)).ConvertedEmployeeId);
            Assert.Equal(employee.Id, Assert.Single(await factory.DocumentsOfAsync(id)).EmployeeId);
            Assert.Equal(
                [CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded, CandidateAuditActions.ConvertedToEmployee],
                await factory.AuditActionsAsync(id));
        }
    }

    [Fact]
    public async Task The_employee_email_is_stored_as_ciphertext()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail("employee");
        var created = await CreateAsync(admin, email);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.ReadyForActivation);

        var employee = await ConvertAsync(admin, created.Candidate.Id);

        var raw = await RawEmailAsync(employee.Id);
        Assert.NotEqual(email, raw);
        Assert.DoesNotContain(email, raw);
        Assert.DoesNotContain("@", raw);
        // Not a copy of the candidate's ciphertext either: it is bound to the employee row.
        var candidateId = created.Candidate.Id;
        var candidateRaw = await factory.QueryAsync(db => db.Database
            .SqlQuery<string>($"""SELECT email AS "Value" FROM hr.candidates WHERE id = {candidateId}""").SingleAsync());
        Assert.NotEqual(candidateRaw, raw);
        Assert.Equal(email, employee.Email);
        Assert.Equal(email, (await EmployeeAsync(employee.Id)).Email);
    }

    [Fact]
    public async Task An_employee_email_ciphertext_copied_to_another_employee_fails_to_decrypt()
    {
        using var admin = await AdminAsync();
        var (victimCandidate, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        var (otherCandidate, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        var victim = await ConvertAsync(admin, victimCandidate);
        var other = await ConvertAsync(admin, otherCandidate);
        var original = await RawEmailAsync(victim.Id);
        var foreign = await RawEmailAsync(other.Id);

        await SetRawEmailAsync(victim.Id, foreign);
        try
        {
            await Assert.ThrowsAnyAsync<CryptographicException>(() => EmployeeAsync(victim.Id));
        }
        finally
        {
            // The database is shared: put the row back so later reads of employees keep working.
            await SetRawEmailAsync(victim.Id, original);
        }

        // The untouched row and the restored row both read normally.
        Assert.Equal(other.Email, (await EmployeeAsync(other.Id)).Email);
        Assert.Equal(victim.Email, (await EmployeeAsync(victim.Id)).Email);
    }

    [Fact]
    public async Task The_candidate_email_ciphertext_copied_to_its_employee_fails_to_decrypt()
    {
        using var admin = await AdminAsync();
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ReadyForActivation);
        var employee = await ConvertAsync(admin, candidateId);
        var original = await RawEmailAsync(employee.Id);
        var employeeId = employee.Id;

        // Same plain text, same key, but bound to hr.candidates.email of another row id.
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.employees SET email = (SELECT email FROM hr.candidates WHERE id = {candidateId}) WHERE id = {employeeId}"));
        try
        {
            await Assert.ThrowsAnyAsync<CryptographicException>(() => EmployeeAsync(employee.Id));
        }
        finally
        {
            await SetRawEmailAsync(employee.Id, original);
        }

        Assert.Equal(employee.Email, (await EmployeeAsync(employee.Id)).Email);
    }
}
