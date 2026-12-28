using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.WithholdingAsserts;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 40: the candidate detail, and every answer that returns one, leaves out what the caller's role may not read.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class WithholdingCandidateTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [MemberData(nameof(Access.AllNames), MemberType = typeof(Access))]
    [Trait("AC", "AC-31.11")]
    [Trait("AC", "AC-31.14")]
    [Trait("AC", "AC-31.18")]
    [Trait("AC", "AC-41.1")]
    [Trait("AC", "AC-41.3")]
    [Trait("AC", "AC-31.24")]
    public async Task The_candidate_detail_holds_only_what_each_permission_allows_alone_or_together(string name)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);

        using var response = await admin.GetWithoutAsync($"{CandidatesUrl}/{worker.CandidateId}", access.Without);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // The raw body, not the page: no withheld value is anywhere in it, and none of the full values is, whatever the caller holds.
        AssertNoFullValues(body, access);
        var detail = System.Text.Json.JsonSerializer.Deserialize<CandidateDetail>(body, System.Text.Json.JsonSerializerOptions.Web)!;
        AssertCandidate(detail, access);

        // AC-31.18: the approval's history text states both rates, or says only that the rate changed; its other entries are unchanged.
        var approved = Assert.Single(detail.History, entry => entry.Action == CandidateAuditActions.Approved);
        Assert.Equal("Pay rate changed.", approved.Reason);
        Assert.Contains(detail.History, entry => entry.Action == CandidateAuditActions.Created);
        Assert.Equal(Masked.UserAgent("TestAgent/1.0"), detail.Signature!.UserAgentMasked);
        Assert.Equal(access.Holds(WithheldGroup.Personal) ? Masked.Ip(Worker.SignerIp) : null, detail.Signature.IpAddressMasked);
        Assert.Equal(access.Holds(WithheldGroup.Personal) ? Masked.Ip(Worker.SignerIp) : null, detail.Induction!.IpAddressMasked);
        Assert.Contains(detail.Documents, document => document.OriginalFileName == Worker.ProofFileName);
    }

    [Theory]
    [InlineData("request-changes", "no-personal")]
    [InlineData("request-changes", "no-health")]
    [InlineData("request-changes", "no-pay")]
    [InlineData("close", "no-personal")]
    [InlineData("close", "no-health")]
    [InlineData("close", "no-pay")]
    [InlineData("close", "nothing")]
    [Trait("AC", "AC-31.11")]
    [Trait("AC", "AC-31.24")]
    public async Task A_review_decision_answers_with_the_same_withholding_as_the_read_and_keeps_the_note_typed_by_hr(string transition, string name)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin, requireReview: true);
        using var anonymous = factory.CreateClient();
        await CompleteWizardAsync(anonymous, TokenOf(created));
        using (var submitted = await PostSubmitAsync(anonymous, TokenOf(created)))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        var url = $"{CandidatesUrl}/{created.Candidate.Id}/{transition}";
        using var response = await admin.SendWithoutAsync(HttpMethod.Post, url, access.Without, new { reason = "Marker note typed by HR." });
        var body = await response.Content.ReadAsStringAsync();
        // A request for changes answers with the detail and the new link; a closing with the detail alone.
        var detail = transition == "request-changes"
            ? System.Text.Json.JsonSerializer.Deserialize<RequestChangesResponse>(body, System.Text.Json.JsonSerializerOptions.Web)!.Candidate
            : System.Text.Json.JsonSerializer.Deserialize<CandidateDetail>(body, System.Text.Json.JsonSerializerOptions.Web)!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // The raw body too: no withheld value and no non-null guarded property, not only the fields the test knows to look at.
        AssertNoFullValues(body, access);
        Assert.Equal(access.Withheld, detail.Withheld);
        Assert.Equal(access.Holds(WithheldGroup.Personal), detail.Onboarding.IrdNumberMasked is not null);
        Assert.Equal(access.Holds(WithheldGroup.Personal), detail.AddressMasked is not null);
        Assert.Equal(access.Holds(WithheldGroup.Health), detail.Onboarding.HealthProvided is not null);
        Assert.Equal(access.Holds(WithheldGroup.Pay), detail.PayRateSet is not null);
        Assert.Equal("Marker note typed by HR.", detail.ReviewNote);
        Assert.Contains(detail.History, entry => entry.Reason == "Marker note typed by HR.");
    }

    [Theory]
    [InlineData("no-personal")]
    [InlineData("no-health")]
    [InlineData("no-pay")]
    [Trait("AC", "AC-31.20")]
    public async Task Approving_without_one_of_the_three_permissions_is_refused_and_changes_nothing(string name)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin, requireReview: true);
        using var anonymous = factory.CreateClient();
        await CompleteWizardAsync(anonymous, TokenOf(created));
        using (var submitted = await PostSubmitAsync(anonymous, TokenOf(created)))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        using var response = await admin.SendWithoutAsync(HttpMethod.Post, $"{CandidatesUrl}/{created.Candidate.Id}/approve", access.Without, new { payRate = 30m });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(CandidateStatus.PendingReview, (await factory.CandidateAsync(created.Candidate.Id)).Status);
        Assert.DoesNotContain(await factory.AuditActionsAsync(created.Candidate.Id), action => action == CandidateAuditActions.Approved);
    }

    // The 409 for an expired visa states a withheld value, so a caller without sensitive_data.read gets the same 403 either way.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("AC", "AC-31.26")]
    public async Task Activating_without_sensitive_data_read_is_refused_the_same_way_whether_or_not_the_visa_has_expired(bool visaExpired)
    {
        using var admin = await AdminAsync();
        Guid id;
        if (visaExpired)
        {
            id = (await CreateAsync(admin)).Candidate.Id;
            var past = DateTimeOffset.UtcNow.AddDays(-5);
            await ChangeAsync(factory, id, candidate =>
            {
                candidate.Fill(past);
                candidate.SaveRightToWork(WorkRightsStatus.WorkVisa, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2), past);
                candidate.Submit(past, hasRightToWorkDocument: true);
                candidate.AgreementGeneratedOnSubmit();
                candidate.SignAgreement();
                candidate.CompleteInduction();
            });
        }
        else
        {
            id = (await factory.InductedAsync(admin)).Id;
        }

        using var response = await admin.SendWithoutAsync(HttpMethod.Post, ActivateUrl(id), Access.NoPersonal.Without);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("right_to_work_expired", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expired", body, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await factory.EmployeesOfAsync(id));
        Assert.Equal(CandidateStatus.ReadyForActivation, (await factory.CandidateAsync(id)).Status);
        Assert.DoesNotContain(await factory.AuditActionsAsync(id), action => action == CandidateAuditActions.Activated);
    }
}
