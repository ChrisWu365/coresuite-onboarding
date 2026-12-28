using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 40: the candidate's personal link opens everything the candidate entered, so only a member who may read all of it gets it back (AC-31.23); a pay rate needs pay.read (AC-31.20).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public partial class WithholdingLinkTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [GeneratedRegex(@"/onboard/([A-Za-z0-9_\-]+)")]
    private static partial Regex LinkInBody();

    private static object InviteBody(string email, Access access) => new
    {
        fullName = "Jane Doe",
        email,
        positionTitle = "Cook",
        payRate = access.Holds(WithheldGroup.Pay) ? 25.5m : (decimal?)null,
        startDate = FutureStartDate,
        sendEmail = false,
    };

    private string EmailedLink(string email) =>
        LinkInBody().Match(Assert.Single(factory.EmailSender.Sent, message => message.To == email).Body).Groups[1].Value;

    [Fact]
    [Trait("AC", "AC-31.23")]
    public async Task With_all_three_permissions_the_link_is_returned_and_emailed_only_when_asked()
    {
        using var admin = await AdminAsync();
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        var email = UniqueEmail();

        using var response = await admin.SendWithoutAsync(HttpMethod.Post, CandidatesUrl, [], InviteBody(email, Access.Full));
        var link = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(link.SubmissionUrl);
        Assert.Equal(LinkEmailResult.NotRequested, link.Email);
        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == email);
    }

    [Theory]
    [MemberData(nameof(Access.RestrictedNames), MemberType = typeof(Access))]
    [Trait("AC", "AC-31.23")]
    [Trait("AC", "AC-31.20")]
    public async Task Without_one_of_the_three_the_response_has_no_link_and_the_candidate_is_emailed_whatever_sendEmail_says(string name)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        var email = UniqueEmail();

        using var response = await admin.SendWithoutAsync(HttpMethod.Post, CandidatesUrl, access.Without, InviteBody(email, access));
        var raw = await response.Content.ReadAsStringAsync();
        var link = System.Text.Json.JsonSerializer.Deserialize<CandidateLinkResponse>(raw, System.Text.Json.JsonSerializerOptions.Web)!;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(link.SubmissionUrl);
        Assert.Equal(LinkEmailResult.Sent, link.Email);
        // The link is in the candidate's mailbox and nowhere in the response, so no token can leak through this caller.
        var token = EmailedLink(email);
        Assert.NotEmpty(token);
        Assert.DoesNotContain(token, raw);
        // Without pay.read the candidate is created without a rate (AC-31.20); with it the rate was sent and stored.
        Assert.Equal(access.Holds(WithheldGroup.Pay) ? 25.5m : null, (await factory.CandidateAsync(link.Candidate.Id)).PayRate);
    }

    [Fact]
    [Trait("AC", "AC-31.23")]
    public async Task When_the_email_cannot_be_sent_the_response_says_so_and_still_has_no_link()
    {
        using var admin = await AdminAsync();
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        var email = $"{FailingMarker}-{Guid.NewGuid():N}@example.com";

        using var response = await admin.SendWithoutAsync(HttpMethod.Post, CandidatesUrl, Access.NoHealth.Without, InviteBody(email, Access.NoHealth));
        var link = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(link.SubmissionUrl);
        Assert.Equal(LinkEmailResult.Failed, link.Email);
    }

    private static string FailingMarker => RecordingEmailSender.FailingRecipientMarker;

    [Theory]
    [InlineData("full", false, true)]
    [InlineData("no-personal", true, false)]
    [InlineData("no-health", true, false)]
    [InlineData("no-pay", true, false)]
    [Trait("AC", "AC-31.23")]
    public async Task A_new_link_follows_the_same_rule_as_the_first_one(string name, bool emailed, bool hasUrl)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var email = created.Candidate.Email;
        var before = factory.EmailSender.Sent.Count(message => message.To == email);

        using var response = await admin.SendWithoutAsync(HttpMethod.Post, $"{CandidatesUrl}/{created.Candidate.Id}/link", access.Without, new { sendEmail = false });
        var link = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(hasUrl, link.SubmissionUrl is not null);
        Assert.Equal(emailed ? LinkEmailResult.Sent : LinkEmailResult.NotRequested, link.Email);
        Assert.Equal(before + (emailed ? 1 : 0), factory.EmailSender.Sent.Count(message => message.To == email));
    }

    [Theory]
    [InlineData("no-pay")]
    [InlineData("only-personal")]
    [InlineData("only-health")]
    [InlineData("nothing")]
    [Trait("AC", "AC-31.20")]
    public async Task A_pay_rate_sent_without_pay_read_is_refused_and_stores_nothing(string name)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        var email = UniqueEmail();

        using var response = await admin.SendWithoutAsync(HttpMethod.Post, CandidatesUrl, access.Without, InviteBody(email, Access.Full));

        Assert.Equal("permission_denied", await ForbiddenReasonAsync(response));
        var list = (await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!;
        Assert.DoesNotContain(list, candidate => candidate.Email == email);
    }

    [Fact]
    [Trait("AC", "AC-31.20")]
    public async Task With_pay_read_a_missing_pay_rate_is_still_400_under_payRate()
    {
        using var admin = await AdminAsync();
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        var email = UniqueEmail();

        using var response = await admin.PostAsJsonAsync(
            CandidatesUrl, new { fullName = "Jane Doe", email, positionTitle = "Cook", payRate = (decimal?)null, startDate = FutureStartDate });

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "payRate", "A pay rate is required.");
        Assert.DoesNotContain((await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!, candidate => candidate.Email == email);
    }

    [Fact]
    [Trait("AC", "AC-31.20")]
    public async Task A_candidate_invited_without_a_pay_rate_goes_to_review_on_submit_whoever_fills_it()
    {
        using var admin = await AdminAsync();
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        var email = UniqueEmail();
        using var created = await admin.SendWithoutAsync(HttpMethod.Post, CandidatesUrl, Access.NoPay.Without, InviteBody(email, Access.NoPay));
        var link = (await created.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;
        var token = EmailedLink(email);

        using var anonymous = factory.CreateClient();
        await CompleteWizardAsync(anonymous, token);
        using var submitted = await PostSubmitAsync(anonymous, token);

        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        Assert.Equal(CandidateStatus.PendingReview, (await factory.CandidateAsync(link.Candidate.Id)).Status);
    }
}
