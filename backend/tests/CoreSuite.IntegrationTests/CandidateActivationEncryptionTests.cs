using System.Security.Cryptography;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>How the employee's email is stored after the activation: ciphertext bound to the employee row.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateActivationEncryptionTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private Task<Employee> EmployeeAsync(Guid id) =>
        factory.QueryAsync(db => db.Employees.AsNoTracking().SingleAsync(employee => employee.Id == id));

    private Task<string> RawEmailAsync(Guid employeeId) => factory.QueryAsync(db => db.Database
        .SqlQuery<string>($"""SELECT email AS "Value" FROM hr.employees WHERE id = {employeeId}""").SingleAsync());

    private Task<int> SetRawEmailAsync(Guid employeeId, string ciphertext) => factory.QueryAsync(db =>
        db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET email = {ciphertext} WHERE id = {employeeId}"));

    private async Task<(Guid CandidateId, Modules.Hr.Features.Employees.EmployeeResponse Employee)> ReadyAndActivatedAsync(HttpClient admin, string? email = null)
    {
        var created = await CreateAsync(admin, email);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.ReadyForActivation);
        return (created.Candidate.Id, await ActivateOkAsync(admin, created.Candidate.Id));
    }

    [Fact]
    [Trait("AC", "AC-17.3")]
    public async Task The_employee_email_is_stored_as_ciphertext()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail("employee");

        var (candidateId, employee) = await ReadyAndActivatedAsync(admin, email);

        var raw = await RawEmailAsync(employee.Id);
        Assert.NotEqual(email, raw);
        Assert.DoesNotContain(email, raw);
        Assert.DoesNotContain("@", raw);
        // Not a copy of the candidate's ciphertext either: it is bound to the employee row.
        var candidateRaw = await factory.QueryAsync(db => db.Database
            .SqlQuery<string>($"""SELECT email AS "Value" FROM hr.candidates WHERE id = {candidateId}""").SingleAsync());
        Assert.NotEqual(candidateRaw, raw);
        Assert.Equal(email, employee.Email);
        Assert.Equal(email, (await EmployeeAsync(employee.Id)).Email);
    }

    [Fact]
    [Trait("AC", "AC-17.3")]
    public async Task An_employee_email_ciphertext_copied_to_another_employee_fails_to_decrypt()
    {
        using var admin = await AdminAsync();
        var (_, victim) = await ReadyAndActivatedAsync(admin);
        var (_, other) = await ReadyAndActivatedAsync(admin);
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
    [Trait("AC", "AC-17.3")]
    public async Task The_candidate_email_ciphertext_copied_to_its_employee_fails_to_decrypt()
    {
        using var admin = await AdminAsync();
        var (candidateId, employee) = await ReadyAndActivatedAsync(admin);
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
