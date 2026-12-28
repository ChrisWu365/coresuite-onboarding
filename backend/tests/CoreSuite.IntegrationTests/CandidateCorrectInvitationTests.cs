using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Correcting an invited candidate (slice 46).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateCorrectInvitationTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-46.15")]
    [Trait("AC", "AC-46.20")]
    public async Task Changed_fields_are_saved_and_named_in_the_history_without_a_new_link()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;
        var start = FutureStartDate.AddDays(3).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var result = await CorrectOkAsync(admin, id, Correction(
            created.Candidate, ("fullName", "Janet"), ("positionTitle", "Chef"), ("payRate", 31.5m), ("startDate", start)));

        Assert.Null(result.Link);
        Assert.Equal("Janet", result.Candidate.FullName);
        Assert.Equal("Chef", result.Candidate.PositionTitle);
        Assert.Equal(start, result.Candidate.StartDate!.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(31.5m, (await factory.CandidateAsync(id)).PayRate);
        var row = Assert.Single(result.Candidate.History, entry => entry.Action == CandidateAuditActions.InvitationCorrected);
        Assert.Equal("fullName, positionTitle, payRate, startDate", row.Reason);
        using var anonymous = factory.CreateClient();
        using var form = await anonymous.GetAsync($"{PortalUrl}/{TokenOf(created)}");
        Assert.Equal(HttpStatusCode.OK, form.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-46.20")]
    public async Task Saving_without_a_change_writes_nothing_and_sends_nothing()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var before = await factory.CandidateAsync(created.Candidate.Id);

        var result = await CorrectOkAsync(admin, created.Candidate.Id, Correction(created.Candidate, ("payRate", before.PayRate)));

        Assert.Null(result.Link);
        Assert.DoesNotContain(result.Candidate.History, entry => entry.Action == CandidateAuditActions.InvitationCorrected);
        Assert.Equal(before.UpdatedAt, (await factory.CandidateAsync(created.Candidate.Id)).UpdatedAt);
        Assert.Empty(factory.EmailedTokens(created.Candidate.Email));
    }

    [Fact]
    [Trait("AC", "AC-46.16")]
    [Trait("AC", "AC-46.24")]
    public async Task A_changed_email_kills_the_old_link_and_emails_a_new_one_to_the_new_address()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var newEmail = UniqueEmail("new");

        var result = await CorrectOkAsync(admin, created.Candidate.Id, Correction(created.Candidate, ("email", newEmail)));

        Assert.Equal(LinkEmailResult.Sent, result.Link!.Email);
        Assert.True(result.Link.ExpiresAt > DateTimeOffset.UtcNow.AddDays(6));
        var token = Assert.Single(factory.EmailedTokens(newEmail));
        Assert.EndsWith($"/onboard/{token}", result.Link.SubmissionUrl);
        using var anonymous = factory.CreateClient();
        using var old = await anonymous.GetAsync($"{PortalUrl}/{TokenOf(created)}");
        using var fresh = await anonymous.GetAsync($"{PortalUrl}/{token}");
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        var row = Assert.Single(result.Candidate.History, entry => entry.Action == CandidateAuditActions.InvitationCorrected);
        Assert.Equal("email", row.Reason);
    }

    [Fact]
    [Trait("AC", "AC-46.24")]
    public async Task A_failed_email_is_reported_and_the_correction_stands()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var newEmail = UniqueEmail(RecordingEmailSender.FailingRecipientMarker);

        var result = await CorrectOkAsync(admin, created.Candidate.Id, Correction(created.Candidate, ("email", newEmail)));

        Assert.Equal(LinkEmailResult.Failed, result.Link!.Email);
        Assert.NotNull(result.Link.SubmissionUrl);
        Assert.Equal(newEmail, (await factory.CandidateAsync(created.Candidate.Id)).Email);
    }

    [Fact]
    [Trait("AC", "AC-46.17")]
    public async Task The_own_address_in_another_case_is_saved_without_a_new_link()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var upper = created.Candidate.Email.ToUpperInvariant();

        var result = await CorrectOkAsync(admin, created.Candidate.Id, Correction(created.Candidate, ("email", upper)));

        Assert.Null(result.Link);
        Assert.Equal(upper, result.Candidate.Email);
        Assert.Equal((await factory.CandidateAsync(created.Candidate.Id)).Email, upper);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("AC", "AC-46.17")]
    public async Task An_address_of_an_employee_or_another_open_candidate_is_refused(bool employee)
    {
        using var admin = await AdminAsync();
        var taken = employee ? (await factory.NewActiveEmployeeAsync(admin)).Email : (await CreateAsync(admin)).Candidate.Email;
        var created = await CreateAsync(admin);

        using var response = await CorrectAsync(admin, created.Candidate.Id, Correction(created.Candidate, ("email", taken.ToUpperInvariant())));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("\"email\"", await response.Content.ReadAsStringAsync());
        Assert.Equal(created.Candidate.Email, (await factory.CandidateAsync(created.Candidate.Id)).Email);
    }

    [Fact]
    [Trait("AC", "AC-46.15")]
    public async Task A_past_start_date_and_bad_fields_are_refused_under_their_field()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;

        using var past = await CorrectAsync(admin, id, Correction(created.Candidate, ("startDate", "2020-01-01")));
        using var blank = await CorrectAsync(admin, id, Correction(created.Candidate, ("fullName", " ")));

        await AssertFieldErrorAsync(past, HttpStatusCode.BadRequest, "startDate", "Start date must be today or later.");
        await AssertFieldErrorAsync(blank, HttpStatusCode.BadRequest, "fullName", "Preferred name is required.");
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-46.19")]
    public async Task Sending_a_pay_rate_without_pay_read_is_refused()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var url = $"{CandidatesUrl}/{created.Candidate.Id}/invitation";

        using var refused = await admin.SendWithoutAsync(HttpMethod.Put, url, Access.NoPay.Without, Correction(created.Candidate, ("payRate", 99m)));
        using var unknown = await admin.SendWithoutAsync(
            HttpMethod.Put, $"{CandidatesUrl}/{Guid.NewGuid()}/invitation", Access.NoPay.Without, Correction(created.Candidate, ("payRate", 99m)));
        using var allowed = await admin.SendWithoutAsync(HttpMethod.Put, url, Access.NoPay.Without, Correction(created.Candidate, ("positionTitle", "Chef")));

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.NotEqual(99m, (await factory.CandidateAsync(created.Candidate.Id)).PayRate);
    }

    [Theory]
    [InlineData("step")]
    [InlineData("document")]
    [Trait("AC", "AC-46.18")]
    public async Task Changing_the_email_after_details_were_entered_needs_all_three_permissions(string entered)
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;
        Assert.False((await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!.HasEnteredDetails);
        using var anonymous = factory.CreateClient();
        if (entered == "step")
        {
            await CompleteWizardAsync(anonymous, TokenOf(created));
        }
        else
        {
            await UploadAsync(anonymous, TokenOf(created), Pdf(), 6);
        }

        Assert.True((await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!.HasEnteredDetails);
        var body = Correction(created.Candidate, ("email", UniqueEmail("other")));
        var url = $"{CandidatesUrl}/{id}/invitation";

        using var refused = await admin.SendWithoutAsync(HttpMethod.Put, url, Access.NoHealth.Without, body);
        using var allowed = await admin.SendWithoutAsync(HttpMethod.Put, url, [], body);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("permission_denied", await ForbiddenReasonAsync(refused));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-46.16")]
    [Trait("AC", "AC-46.31")]
    public async Task Before_details_were_entered_a_restricted_member_changes_the_email_but_gets_no_link()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var newEmail = UniqueEmail("restricted");

        using var response = await admin.SendWithoutAsync(
            HttpMethod.Put, $"{CandidatesUrl}/{created.Candidate.Id}/invitation", Access.NoHealth.Without, Correction(created.Candidate, ("email", newEmail)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<CorrectInvitationResponse>())!;
        Assert.Null(result.Link!.SubmissionUrl);
        Assert.Equal(LinkEmailResult.Sent, result.Link.Email);
        Assert.DoesNotContain(Assert.Single(factory.EmailedTokens(newEmail)), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-46.16")]
    public async Task Returning_the_new_link_writes_a_personal_link_view()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;
        var before = await ViewsAsync(admin, id);

        await CorrectOkAsync(admin, id, Correction(created.Candidate, ("email", UniqueEmail("view"))));

        Assert.Equal(before + 1, await ViewsAsync(admin, id));
    }

    private static async Task<int> ViewsAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<CoreSuite.Modules.Hr.Features.SensitiveViews.SensitiveViewPage>(SensitiveViewKit.CandidateLog(id)))!.Items.Count;
}
