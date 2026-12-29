using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CorrectionKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The row locks of the slice 46 handlers: each request must wait for a second connection that holds the row. <c>FOR KEY SHARE</c> is
/// held because the request updates the row without changing a key, so only the handler's own lock can make it wait. The second
/// connection also moves the record, so the request is judged by the status the first left (AC-46.32).
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class CorrectionLockTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData("close")]
    [InlineData("correct")]
    [Trait("AC", "AC-46.32")]
    public async Task A_candidate_action_waits_for_the_candidate_row(string action)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);
        var email = (await factory.CandidateAsync(id)).Email;

        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.candidates WHERE id = {id} FOR KEY SHARE"),
            () => action == "close"
                ? CloseAsync(admin, id)
                : CorrectAsync(admin, id, new { fullName = "Locked Name", email, positionTitle = "Cook" }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-46.32")]
    public async Task Closing_waits_for_a_signing_in_progress_and_is_then_refused()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ContractReady);

        using var response = await factory.SendWhileRowIsLockedAsync(id, candidate => candidate.SignAgreement(), () => CloseAsync(admin, id));

        // Judged by the status the signing left: a reason alone no longer fits (AC-46.7, slice 49).
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(CandidateStatus.ContractSigned, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-46.32")]
    public async Task Correcting_waits_for_a_submission_in_progress_and_is_then_refused()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);
        var email = (await factory.CandidateAsync(id)).Email;

        using var response = await factory.SendWhileRowIsLockedAsync(
            id, candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow),
            () => CorrectAsync(admin, id, new { fullName = "Too Late", email, positionTitle = "Cook" }));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.NotEqual("Too Late", (await factory.CandidateAsync(id)).FullName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "AC-46.32")]
    public async Task An_offboarding_correction_waits_for_the_employee_row(bool cancel)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewOffboardingEmployeeAsync(admin);

        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.employees WHERE id = {employee.Id} FOR KEY SHARE"),
            () => cancel ? CancelAsync(admin, employee.Id) : ChangeLastDayAsync(admin, employee.Id, "2026-05-01"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-46.32")]
    public async Task Cancelling_waits_for_a_completion_in_progress_and_is_then_refused()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewOffboardingEmployeeAsync(admin);

        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                var rows = await db.Employees.FromSql($"SELECT *, xmin FROM hr.employees WHERE id = {employee.Id} FOR UPDATE").ToListAsync();
                rows.Single().CompleteOffboarding();
                await db.SaveChangesAsync();
            },
            () => CancelAsync(admin, employee.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await factory.AuditOfAsync(employee.Id, EmployeeAuditActions.OffboardingCancelled));
    }

    // A request for changes replaces the token, a key column, so its UPDATE waits even without the handler's lock. What the lock
    // adds is that the request is judged by the status the first one left.
    [Fact]
    [Trait("AC", "AC-46.32")]
    public async Task Requesting_changes_waits_for_a_closing_in_progress_and_is_then_refused()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);

        using var response = await factory.SendWhileRowIsLockedAsync(
            id, candidate => candidate.Close("Position filled."),
            () => ReviewTestKit.PostReviewAsync(admin, id, ReviewTestKit.RequestChanges, new { reason = "Again." }));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(CandidateStatus.Closed, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-46.3")]
    public async Task Closing_waits_for_the_row_lock_of_the_agreement()
    {
        using var admin = await AdminAsync();
        var created = await CandidatesApiTests.CreateAsync(admin);
        var id = created.Candidate.Id;
        using var anonymous = factory.CreateClient();
        await PortalTestKit.CompleteWizardAsync(anonymous, CandidatesApiTests.TokenOf(created));
        using (var submitted = await PortalTestKit.PostSubmitAsync(anonymous, CandidatesApiTests.TokenOf(created)))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contracts WHERE candidate_id = {id} FOR KEY SHARE"),
            () => CloseAsync(admin, id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-46.17")]
    public async Task Correcting_the_email_waits_for_another_request_about_the_same_address()
    {
        using var admin = await AdminAsync();
        var created = await CandidatesApiTests.CreateAsync(admin);
        var newEmail = CandidatesApiTests.UniqueEmail("locked");

        using var response = await factory.SendWhileHeldAsync(
            db => db.LockEmailAsync(newEmail, CancellationToken.None),
            () => CorrectAsync(admin, created.Candidate.Id, Correction(created.Candidate, ("email", newEmail))));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
