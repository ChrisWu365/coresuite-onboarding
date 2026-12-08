using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Shared steps of every test that needs an employee (Slice 17): the only way to one is the activation, so a worker is made
/// through the real flow (invite, portal, signature, induction, activation) and never by a shortcut.
/// </summary>
internal static class ActivationKit
{
    public static string ActivateUrl(Guid candidateId) => $"{CandidatesUrl}/{candidateId}/activate";

    public static Task<HttpResponseMessage> PostActivateAsync(HttpClient client, Guid candidateId) =>
        client.PostAsync(ActivateUrl(candidateId), null);

    /// <summary>Activates a candidate that is ready (or already activated) and returns the employee the 200 carries.</summary>
    public static async Task<EmployeeResponse> ActivateOkAsync(HttpClient client, Guid candidateId)
    {
        using var response = await PostActivateAsync(client, candidateId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeResponse>())!;
    }

    /// <summary>
    /// A candidate that went through the whole portal (details, agreement, induction) and is activated by <paramref name="admin"/>:
    /// the employee is <c>Active</c> and holds the signed agreement, the documents and the onboarding H&amp;S results.
    /// </summary>
    public static async Task<(EmployeeResponse Employee, Guid CandidateId, string Token)> ActivateWorkerAsync(
        this ApiFactory factory, HttpClient admin, string? email = null)
    {
        var (id, token) = await factory.ContractSignedAsync(admin, email);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        return (await ActivateOkAsync(admin, id), id, token);
    }

    /// <summary>
    /// An <c>Active</c> employee made through <see cref="ActivateWorkerAsync"/>, with no start date: the activation copies the
    /// candidate's (always in the future), and the many tests that assign sites with fixed past dates need an employee without one.
    /// The start date is cleared through the entity and the queued emails are sent. Tests of the activation itself use <see cref="ActivateWorkerAsync"/>.
    /// </summary>
    public static async Task<EmployeeResponse> NewActiveEmployeeAsync(this ApiFactory factory, HttpClient admin)
    {
        var employee = (await factory.ActivateWorkerAsync(admin)).Employee;
        await factory.QueryAsync(async db =>
        {
            var row = await db.Employees.SingleAsync(candidate => candidate.Id == employee.Id);
            row.UpdateProfile(
                row.FullName, row.Email, row.PositionTitle,
                new EmployeeProfile(row.DateOfBirth, row.Phone, row.Address, row.EmergencyContactName, row.EmergencyContactPhone, row.EmergencyContactRelationship, null));
            return await db.SaveChangesAsync();
        });
        // The activation queued the candidate's completion email and, for any H&S still to do, the employee's link email.
        // They are sent now so a test sees only the mail its own requests cause.
        await factory.DrainOutboxAsync();
        return employee;
    }

    /// <summary>
    /// A row from before Slice 17: an employee still <c>OnboardingInProgress</c>, which nothing can create any more. Built through
    /// the entity (never SQL on the status) for tests of what is still allowed on such rows: listing, H&amp;S, offboarding.
    /// </summary>
    public static async Task<EmployeeResponse> NewLegacyEmployeeAsync(this ApiFactory factory, HttpClient admin)
    {
        var candidateId = (await CreateAsync(admin)).Candidate.Id;
        var employee = Employee.Create(candidateId, "Legacy Hire", $"legacy-{Guid.NewGuid():N}@example.com", "Site Manager");
        await factory.QueryAsync(async db =>
        {
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            return 0;
        });
        return new EmployeeResponse(
            employee.Id, candidateId, employee.FullName, employee.Email, employee.PositionTitle, employee.LifecycleStatus, employee.CreatedAt);
    }

    /// <summary>The audit rows that record an employee's activation (there is exactly one on an activated worker).</summary>
    public static async Task<List<AuditLog>> ActivationAuditAsync(this ApiFactory factory, Guid employeeId) =>
        [.. (await factory.EmployeeAuditAllAsync(employeeId)).Where(log => log.Action == EmployeeAuditActions.Activated)];
}
