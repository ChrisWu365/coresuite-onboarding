using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>A candidate to seed for a bulk activation.</summary>
internal sealed record ReadyPerson(
    string Name, string? Email = null, DateOnly? VisaExpiry = null, CandidateStatus Status = CandidateStatus.ReadyForActivation);

/// <summary>Shared steps of the bulk activation tests (slice 62).</summary>
internal static class BulkActivationKit
{
    public const string Url = "/api/admin/candidates/bulk/activate";

    public const string ReadyIdsUrl = "/api/admin/candidates/ready-ids";

    public static Task<HttpResponseMessage> PostActivationAsync(
        this HttpClient client, Guid[]? ids, bool validateOnly, CancellationToken ct = default) =>
        client.PostAsJsonAsync(Url, new { candidateIds = ids, validateOnly }, ct);

    public static Task<BulkActivationResult> CheckAsync(this HttpClient client, params Guid[] ids) => client.AnswerAsync(ids, true);

    public static Task<BulkActivationResult> ActivateAllAsync(this HttpClient client, params Guid[] ids) => client.AnswerAsync(ids, false);

    private static async Task<BulkActivationResult> AnswerAsync(this HttpClient client, Guid[] ids, bool validateOnly)
    {
        using var response = await client.PostActivationAsync(ids, validateOnly);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BulkActivationResult>())!;
    }

    public static ActivationOutcome[] Outcomes(this BulkActivationResult result) => [.. result.People.Select(person => person.Outcome)];

    /// <summary>The outcomes in the order of <paramref name="ids"/>, whatever order the answer has.</summary>
    public static ActivationOutcome[] OutcomesOf(this BulkActivationResult result, params Guid[] ids) =>
        [.. ids.Select(id => result.People.Single(person => person.CandidateId == id).Outcome)];

    /// <summary>Candidates of the company the test works in, seeded through the entities; ids in the given order.</summary>
    public static Task<Guid[]> SeedReadyAsync(this ApiFactory factory, params ReadyPerson[] people) => factory.QueryAsync(async db =>
    {
        var added = people.Select(person => Add(db, person)).ToList();
        await db.SaveChangesAsync();
        return added.Select(candidate => candidate.Id).ToArray();
    });

    private static Candidate Add(HrDbContext db, ReadyPerson person)
    {
        if (person.VisaExpiry is not { } expiry)
        {
            return PagedListSeed.AddApplicant(db, person.Name, person.Status, email: person.Email);
        }

        // A lapsed visa is only accepted when the details are saved before the expiry.
        var now = new DateTimeOffset(expiry.AddDays(-2).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        var (candidate, _) = Candidate.Create(person.Name, person.Email ?? $"{Guid.NewGuid():N}@example.com", "Cook", now);
        candidate.Fill(now);
        candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, expiry, now);
        candidate.Submit(now, hasRightToWorkDocument: true);
        DashboardSeed.GenerateAgreement(candidate, now);
        candidate.SignAgreement();
        candidate.CompleteInduction();
        db.Candidates.Add(candidate);
        return candidate;
    }

    /// <summary>The employees of the company, by the candidate they came from.</summary>
    public static Task<List<Employee>> EmployeesFromAsync(this ApiFactory factory, params Guid[] candidateIds) =>
        factory.QueryAsync(db => db.Employees.AsNoTracking()
            .Where(employee => employee.CandidateId != null && candidateIds.Contains(employee.CandidateId.Value))
            .ToListAsync());

    /// <summary>Removes the queued emails of every company, so a later test's sender run does not meet them.</summary>
    public static Task EmptyEmailOutboxAsync(this ApiFactory factory) =>
        factory.OwnerQueryAsync(db => db.Database.ExecuteSqlRawAsync("DELETE FROM hr.email_outbox"));
}

/// <summary>A company of its own with everything the real invitation needs.</summary>
internal static class ActivationCompanyKit
{
    public static async Task<BulkCompany> NewSiteCompanyForActivationAsync(this ApiFactory factory)
    {
        var company = await factory.CompanyAsync();
        using var working = company.Enter();
        // A company made straight in the database has no email templates and no contract template yet.
        await factory.Services.InitializeHrModuleAsync();
        await ContractTemplateKit.EnsureActiveTemplateAsync(company.Admin);
        return company;
    }
}
