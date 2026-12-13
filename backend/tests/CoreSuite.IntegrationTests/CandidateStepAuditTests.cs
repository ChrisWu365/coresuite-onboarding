using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using System.Net.Http.Json;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Saving a step leaves a trace of which step and when, never of what; a visa that lapses is caught again at submit.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateStepAuditTests(ApiFactory factory)
{
    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    // The business "today": the New Zealand calendar day, as the server computes it.
    private static DateOnly NzToday() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland")).DateTime);

    [Fact]
    public async Task Every_saved_step_writes_one_audit_row_naming_the_step_and_none_of_its_values()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        foreach (var (route, body) in ValidSteps)
        {
            using var saved = await PutStepAsync(client, token, route, body);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        // The bank account changes later: that is a second row, which is the point of the trace.
        using var changed = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("bankAccount", "01-0102-0300000-00")));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        // A refused save (invalid IRD number) changes nothing and leaves no row.
        using var refused = await PutStepAsync(client, token, "tax-and-bank", Edit(ValidTaxAndBank, ("irdNumber", "136410133")));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        var logs = await factory.AuditLogsAsync(id);
        var steps = logs.Where(log => log.Action == CandidateAuditActions.StepSaved).ToList();
        Assert.Equal(
            [CandidateAuditActions.Created, .. Enumerable.Repeat(CandidateAuditActions.StepSaved, 5)], logs.Select(log => log.Action));
        Assert.Equal(["Identity", "RightToWork", "TaxAndBank", "Health", "TaxAndBank"], steps.Select(log => log.Reason));
        Assert.All(steps, log =>
        {
            Assert.Equal(AuditLog.CandidateActor, log.Actor);
            Assert.Null(log.FromStatus);
            Assert.Null(log.ToStatus);
        });
        var everything = string.Join('|', logs.SelectMany(log => new[] { log.Action, log.FromStatus, log.ToStatus, log.Reason, log.Actor }));
        foreach (var value in new[] { "Jane", "Doe", "49091850", "49-091-850", "12-3456", "01-0102", "Peanuts", "021 555", "Queen Street" })
        {
            Assert.DoesNotContain(value, everything);
        }
    }

    [Fact]
    public async Task A_save_the_portal_refuses_leaves_no_audit_row()
    {
        var (id, token) = await NewCandidateAsync();
        await factory.MoveToAsync(id, CandidateStatus.PendingReview);
        using var client = factory.CreateClient();

        using var locked = await PutStepAsync(client, token, "health", ValidHealth);

        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        Assert.DoesNotContain(CandidateAuditActions.StepSaved, await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-10.7")]
    [Trait("AC", "AC-10.9")]
    public async Task A_visa_that_lapsed_between_the_step_save_and_the_submission_is_refused_on_the_expiry_field()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var tomorrow = NzToday().AddDays(1);
        var visa = new { status = "WorkVisa", visaExpiryDate = tomorrow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) };
        foreach (var (route, body) in ValidSteps)
        {
            using var saved = await PutStepAsync(client, token, route, route == "right-to-work" ? visa : body);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        await UploadAsync(client, token, Pdf(), CoreSuite.Modules.Hr.Documents.DocumentTypeIds.RightToWork);
        await factory.LapseVisaAsync(id, NzToday().AddDays(-1));

        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        using var response = await PostSubmitAsync(client, token);

        Assert.DoesNotContain(OnboardingStep.RightToWork, form.CompletedSteps);
        Assert.True(form.Onboarding.VisaExpired);
        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "visaExpiryDate", "Visa expiry date must be today or later.");
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(id)).Status);

        // Renewing the visa in the wizard makes the same link submit.
        using var renewed = await PutStepAsync(client, token, "right-to-work", visa);
        using var accepted = await PostSubmitAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }
}
