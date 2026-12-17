using System.Net.Http.Json;
using System.Net;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The blind index of the email: the entities keep it current on every save, and the duplicate-email lookups use it
/// instead of decrypting rows.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailFingerprintTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private string Expected(string email) =>
        factory.Services.GetRequiredService<IFieldProtector>().Fingerprint(email.Trim().ToLowerInvariant(), "email");

    internal static Task<string> FingerprintOfAsync(ApiFactory factory, string table, Guid id) =>
        factory.QueryAsync(db => table == "candidates"
            ? db.Database.SqlQuery<string>($"SELECT COALESCE(email_fingerprint, '<null>') AS \"Value\" FROM hr.candidates WHERE id = {id}").SingleAsync()
            : db.Database.SqlQuery<string>($"SELECT COALESCE(email_fingerprint, '<null>') AS \"Value\" FROM hr.employees WHERE id = {id}").SingleAsync());

    [Fact]
    [Trait("AC", "AC-02.36")]
    [Trait("AC", "AC-03.33")]
    public async Task Create_convert_and_update_each_store_the_fingerprint_of_the_normalized_email()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin, $"Mixed.{Guid.NewGuid():N}@Example.com");
        Assert.Equal(Expected(created.Candidate.Email), await FingerprintOfAsync(factory, "candidates", created.Candidate.Id));

        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.ReadyForActivation);
        var employee = await ActivateOkAsync(admin, created.Candidate.Id);
        Assert.Equal(Expected(created.Candidate.Email), await FingerprintOfAsync(factory, "employees", employee.Id));

        var changed = $"  Changed.{Guid.NewGuid():N}@Example.com ";
        var body = ValidUpdate();
        body["email"] = changed;
        using var update = await PutAsync(admin, employee.Id, body);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(Expected(changed), await FingerprintOfAsync(factory, "employees", employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-02.36")]
    [Trait("AC", "AC-03.33")]
    public async Task The_lookups_use_the_index_and_never_decrypt_other_rows()
    {
        // An employee row whose email column cannot be decrypted at all, but which carries a fingerprint. A lookup that
        // decrypted every row (the previous design) would throw on it; an indexed lookup finds it by fingerprint only.
        using var admin = await AdminAsync();
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);
        var strayId = Guid.NewGuid();
        var strayEmail = UniqueEmail("undecryptable");
        var fingerprint = Expected(strayEmail);
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO hr.employees (id, tenant_id, candidate_id, full_name, email, email_fingerprint, position_title, lifecycle_status, created_at, updated_at)
            VALUES ({strayId}, {DefaultTenant.Id}, {candidateId}, 'Stray Row', 'not-a-valid-ciphertext', {fingerprint}, 'Site Manager', 'OnboardingInProgress', now(), now())
            """));
        try
        {
            using var other = await PostCreateAsync(admin, UniqueEmail("fresh"));
            using var taken = await PostCreateAsync(admin, strayEmail.ToUpperInvariant());

            Assert.Equal(HttpStatusCode.Created, other.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);

            var employee = await factory.NewEmployeeAsync(admin);
            using var update = await PutAsync(admin, employee.Id, new Dictionary<string, object?>(ValidUpdate()) { ["email"] = strayEmail });
            Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        }
        finally
        {
            // The database is shared: the stray row must not be seen by a later test.
            await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"DELETE FROM hr.employees WHERE id = {strayId}"));
        }
    }

    [Fact]
    [Trait("AC", "AC-26.1")]
    public async Task The_former_employee_lookup_uses_the_index_and_never_decrypts_other_rows()
    {
        // An ended employee whose email cannot be decrypted but carries a fingerprint: the rehire lookup and the candidate
        // detail find it by fingerprint alone (and read only its name and end date), so a decrypting scan would throw on it.
        using var admin = await AdminAsync();
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);
        var strayId = Guid.NewGuid();
        var strayEmail = UniqueEmail("former");
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO hr.employees (id, tenant_id, candidate_id, full_name, email, email_fingerprint, position_title, lifecycle_status, end_date, created_at, updated_at)
            VALUES ({strayId}, {DefaultTenant.Id}, {candidateId}, 'Former Stray', 'not-a-valid-ciphertext', {Expected(strayEmail)}, 'Site Manager', 'Inactive', '2026-03-31', now(), now())
            """));
        try
        {
            using var created = await PostCreateAsync(admin, strayEmail.ToUpperInvariant());
            var link = (await created.Content.ReadFromJsonAsync<CoreSuite.Modules.Hr.Features.Candidates.CandidateLinkResponse>())!;
            var detail = await admin.GetFromJsonAsync<CoreSuite.Modules.Hr.Features.Candidates.CandidateDetail>($"{CandidatesUrl}/{link.Candidate.Id}");

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(strayId, detail!.PreviousEmployment!.Id);
            Assert.Equal("Former Stray", detail.PreviousEmployment.FullName);
        }
        finally
        {
            await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"DELETE FROM hr.employees WHERE id = {strayId}"));
        }
    }

    private static Task<HttpResponseMessage> PostCreateAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync(CandidatesUrl, new { fullName = "Jane Doe", email, positionTitle = "Cook", payRate = 25.5m, startDate = CandidatesApiTests.FutureStartDate, sendEmail = false });
}
