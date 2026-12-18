using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The recruiter's invite (preferred name, mobile phone, job role, pay rate) and candidates that predate it.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateInviteTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-10.1")]
    public async Task Create_stores_the_pay_rate_and_the_mobile_phone_encrypted()
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail();

        using var response = await admin.PostAsJsonAsync(CandidatesUrl, new
        {
            fullName = " Janey ",
            email,
            positionTitle = "Packer",
            payRate = 24.95m,
            startDate = CandidatesApiTests.FutureStartDate,
            mobilePhone = " +64 21 555 0100 ",
            sendEmail = true,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;
        Assert.Equal("Janey", link.Candidate.FullName);
        Assert.Equal("Packer", link.Candidate.PositionTitle);
        Assert.Equal(CandidateStatus.Invited, link.Candidate.Status);
        var row = await factory.CandidateAsync(link.Candidate.Id);
        Assert.Equal(24.95m, row.PayRate);
        Assert.Equal("+64 21 555 0100", row.Phone);
        var raw = await factory.RawColumnsAsync(link.Candidate.Id);
        Assert.NotNull(raw.Phone);
        Assert.DoesNotContain("555", raw.Phone);
        // The invite's mobile pre-fills the wizard, the preferred name shows in lists and emails.
        using var anonymous = factory.CreateClient();
        var form = (await anonymous.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{TokenOf(link)}"))!;
        Assert.Equal("+64 21 555 0100", form.Phone);
        Assert.Equal("Janey", form.FullName);
        Assert.Contains("Janey", Assert.Single(factory.EmailSender.Sent, message => message.To == email).Body);
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{link.Candidate.Id}"))!;
        Assert.True(detail.PayRateSet);
        Assert.Equal("+64 21 555 0100", detail.Phone);
    }

    [Fact]
    [Trait("AC", "AC-10.1")]
    public async Task The_mobile_phone_is_optional_and_the_pay_rate_may_sit_on_either_edge()
    {
        using var admin = await AdminAsync();

        using var lowest = await admin.PostAsJsonAsync(
            CandidatesUrl, new { fullName = "Low", email = UniqueEmail(), positionTitle = "Cook", payRate = 0.01m, startDate = CandidatesApiTests.FutureStartDate });
        using var highest = await admin.PostAsJsonAsync(
            CandidatesUrl, new { fullName = new string('n', 100), email = UniqueEmail(), positionTitle = "Cook", payRate = 1000, startDate = CandidatesApiTests.FutureStartDate, mobilePhone = new string('1', 50) });

        Assert.Equal(HttpStatusCode.Created, lowest.StatusCode);
        Assert.Equal(HttpStatusCode.Created, highest.StatusCode);
        var lowRow = await factory.CandidateAsync((await lowest.Content.ReadFromJsonAsync<CandidateLinkResponse>())!.Candidate.Id);
        Assert.Null(lowRow.Phone);
        Assert.Equal(0.01m, lowRow.PayRate);
    }

    [Theory]
    [Trait("AC", "AC-10.2")]
    [InlineData("""{ "payRate": 0 }""", "payRate")]
    [InlineData("""{ "payRate": -5 }""", "payRate")]
    [InlineData("""{ "payRate": 1000.01 }""", "payRate")]
    [InlineData("""{ "payRate": 25.555 }""", "payRate")]
    [InlineData("""{ "payRate": 25.5, "mobilePhone": "@51@" }""", "mobilePhone")]
    [InlineData("""{ "payRate": 25.5, "fullName": "@101@" }""", "fullName")]
    [InlineData("""{ "payRate": 25.5, "positionTitle": "" }""", "positionTitle")]
    public async Task An_invalid_invite_returns_400_naming_the_field_and_nothing_is_stored_or_emailed(string overrides, string field)
    {
        using var admin = await AdminAsync();
        var email = UniqueEmail();
        var body = System.Text.Json.Nodes.JsonNode.Parse($$"""{ "fullName": "Jane", "email": "{{email}}", "positionTitle": "Cook", "startDate": "2099-01-01", "sendEmail": true }""")!.AsObject();
        foreach (var (name, value) in System.Text.Json.Nodes.JsonNode.Parse(overrides.Replace("@51@", new string('1', 51)).Replace("@101@", new string('n', 101)))!.AsObject().ToList())
        {
            body[name] = value?.DeepClone();
        }

        using var response = await admin.PostAsync(CandidatesUrl, new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == email);
        var list = (await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!;
        Assert.DoesNotContain(list, candidate => candidate.Email == email);
    }

    [Theory]
    [Trait("AC", "AC-10.2")]
    [InlineData("""{ "fullName": "Jane", "email": "pay-missing@example.com", "positionTitle": "Cook" }""")]
    [InlineData("""{ "fullName": "Jane", "email": "pay-text@example.com", "positionTitle": "Cook", "payRate": "abc" }""")]
    [InlineData("""{ "fullName": "Jane", "email": "pay-null@example.com", "positionTitle": "Cook", "payRate": null }""")]
    public async Task A_missing_or_non_numeric_pay_rate_returns_400_and_stores_nothing(string body)
    {
        using var admin = await AdminAsync();

        using var response = await admin.PostAsync(CandidatesUrl, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var email = System.Text.Json.Nodes.JsonNode.Parse(body)!["email"]!.GetValue<string>();
        var list = (await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!;
        Assert.DoesNotContain(list, candidate => candidate.Email == email);
    }

    [Fact]
    [Trait("AC", "AC-10.3")]
    public async Task A_candidate_created_before_the_wizard_still_lists_opens_and_is_approved_with_the_terms_it_lacks()
    {
        using var admin = await AdminAsync();
        // Created the old way: no pay rate, no mobile phone, none of the wizard fields; submitted with the six old details (filled through the entity, then the wizard columns are emptied).
        var (candidate, token) = Candidate.Create("Old Timer", UniqueEmail(), "Cook", DateTimeOffset.UtcNow);
        candidate.FillAndSubmit(DateTimeOffset.UtcNow);
        await factory.QueryAsync(async db =>
        {
            db.Candidates.Add(candidate);
            return await db.SaveChangesAsync();
        });
        var id = candidate.Id;
        await factory.StripWizardDetailsAsync(id);

        var list = (await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!;
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        // Invited before the agreement flow: no pay rate, no start date and no locked template, so the review supplies them.
        using var approve = await admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/approve", new { payRate = 24m, startDate = FutureStartDate });

        Assert.Contains(list, row => row.Id == id && row.Status == CandidateStatus.PendingReview);
        Assert.False(detail.PayRateSet);
        Assert.Equal("021 555 0100", detail.Phone);
        Assert.Null(detail.Onboarding.LegalFirstName);
        Assert.Null(detail.Onboarding.IrdNumberMasked);
        Assert.False(detail.Onboarding.HealthProvided);
        Assert.False(detail.Onboarding.VisaExpired);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        var approved = (await approve.Content.ReadFromJsonAsync<ApproveResponse>())!;
        Assert.Equal(CandidateStatus.ContractReady, approved.Candidate.Status);
        Assert.True(approved.Candidate.PayRateSet);
        Assert.NotNull(approved.Candidate.ContractTemplate);
        Assert.NotNull(token);
    }

    [Fact]
    [Trait("AC", "AC-10.3")]
    [Trait("AC", "AC-10.4")]
    public async Task A_legacy_candidates_link_opens_the_wizard_at_the_first_incomplete_step()
    {
        var (candidate, token) = Candidate.Create("Old Draft", UniqueEmail(), "Cook", DateTimeOffset.UtcNow);
        await factory.QueryAsync(async db =>
        {
            db.Candidates.Add(candidate);
            return await db.SaveChangesAsync();
        });
        using var anonymous = factory.CreateClient();

        var form = (await anonymous.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;

        Assert.Equal("Old Draft", form.FullName);
        Assert.Empty(form.CompletedSteps);
        Assert.Null(form.Onboarding.LegalFirstName);
        Assert.Null(form.Onboarding.WorkRightsStatus);
        Assert.Null(form.Phone);
    }
}
