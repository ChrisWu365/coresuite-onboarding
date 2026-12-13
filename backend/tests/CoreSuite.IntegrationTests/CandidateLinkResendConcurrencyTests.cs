using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateLinkResendConcurrencyTests(ApiFactory factory)
{
    private async Task<(Guid Id, string Token)> ExpiredCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        await factory.ExpireLinkAsync(created.Candidate.Id);
        return (created.Candidate.Id, TokenOf(created));
    }

    [Fact]
    [Trait("AC", "AC-11.8")]
    public async Task Simultaneous_resends_with_one_expired_token_issue_one_link_and_send_one_email()
    {
        var (id, token) = await ExpiredCandidateAsync();
        using var client = factory.CreateClient();
        var sentBefore = factory.EmailSender.Sent.Count;

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => client.PostAsync($"{PortalUrl}/{token}/resend-link", content: null)));

        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Accepted);
            Assert.All(responses.Where(response => response.StatusCode != HttpStatusCode.Accepted), response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
            Assert.Single(factory.EmailSender.Sent.Skip(sentBefore));
            Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.LinkResent], await factory.AuditActionsAsync(id));
        }
        finally
        {
            Array.ForEach(responses, response => response.Dispose());
        }
    }

    [Fact]
    [Trait("AC", "AC-11.8")]
    public async Task A_resend_waits_for_the_row_lock_and_then_finds_the_replaced_token_gone()
    {
        var (id, token) = await ExpiredCandidateAsync();
        using var client = factory.CreateClient();
        var attempts = factory.EmailSender.Attempts;

        // token_hash carries a unique index, so rotating it is a key update that conflicts with any row lock; the
        // lock is held with the token already replaced, and only the handler's own lock makes it re-check the token
        // after the wait. Without that lock the request would act on the old row and answer 202.
        using var response = await factory.SendWhileRowIsLockedAsync(
            id, candidate => candidate.RegenerateToken(DateTimeOffset.UtcNow), () => client.PostAsync($"{PortalUrl}/{token}/resend-link", content: null));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(attempts, factory.EmailSender.Attempts);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }
}
