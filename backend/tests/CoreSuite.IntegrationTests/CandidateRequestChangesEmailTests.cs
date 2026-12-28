using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A request for changes is emailed with the reason and a new link (slice 46).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateRequestChangesEmailTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-46.22")]
    [Trait("AC", "AC-46.23")]
    public async Task The_candidate_is_emailed_the_reason_as_typed_and_only_the_new_link_works()
    {
        const string Reason = "Fix <b>{{Link}}</b> & upload again.";
        using var admin = await AdminAsync();
        var (id, oldToken) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var email = (await factory.CandidateAsync(id)).Email;

        using var response = await PostReviewAsync(admin, id, RequestChanges, new { reason = Reason });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<RequestChangesResponse>())!;
        Assert.Equal(CandidateStatus.Invited, result.Candidate.Status);
        Assert.Equal(LinkEmailResult.Sent, result.Link.Email);
        var sent = Assert.Single(factory.EmailSender.Sent, message => message.To == email);
        Assert.Equal("Please update your details", sent.Subject);
        Assert.Contains(Reason, sent.Body);
        var token = Assert.Single(factory.EmailedTokens(email));
        Assert.EndsWith($"/onboard/{token}", result.Link.SubmissionUrl);
        using var anonymous = factory.CreateClient();
        using var old = await anonymous.GetAsync($"{PortalUrl}/{oldToken}");
        using var fresh = await anonymous.GetAsync($"{PortalUrl}/{token}");
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "AC-46.24")]
    public async Task A_failed_email_or_a_restricted_member_still_moves_the_candidate(bool restricted)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var url = $"{CandidatesUrl}/{id}/request-changes";
        factory.EmailSender.BeforeSend = restricted ? null : () => throw new InvalidOperationException("Mail is down.");

        try
        {
            using var response = await admin.SendWithoutAsync(HttpMethod.Post, url, restricted ? Access.NoPay.Without : [], new { reason = "Again." });
            var result = (await response.Content.ReadFromJsonAsync<RequestChangesResponse>())!;

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(restricted ? LinkEmailResult.Sent : LinkEmailResult.Failed, result.Link.Email);
            Assert.Equal(restricted, result.Link.SubmissionUrl is null);
            Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(id)).Status);
            Assert.Contains(CandidateAuditActions.ChangesRequested, await factory.AuditActionsAsync(id));
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }
    }
}
