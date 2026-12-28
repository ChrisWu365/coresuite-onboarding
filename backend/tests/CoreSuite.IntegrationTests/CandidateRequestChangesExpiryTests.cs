using System.Net;
using CoreSuite.Modules.Hr.Candidates;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateRequestChangesExpiryTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-02.35")]
    public async Task Requesting_changes_resets_the_link_expiry_to_seven_days_from_now()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var (id, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        // The review outlasted the link.
        await factory.ExpireLinkAsync(id);
        var before = DateTimeOffset.UtcNow;

        using var response = await PostReviewAsync(admin, id, RequestChanges, BodyFor(RequestChanges));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expiry = (await factory.CandidateAsync(id)).TokenExpiresAt;
        Assert.InRange(expiry, before + Candidate.TokenLifetime, DateTimeOffset.UtcNow + Candidate.TokenLifetime);
        // The emailed link works for the candidate; the old one does not.
        using var candidate = factory.CreateClient();
        using var old = await candidate.GetAsync($"{PortalUrl}/{token}");
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        var newToken = factory.EmailedTokens((await factory.CandidateAsync(id)).Email)[^1];
        using var form = await candidate.GetAsync($"{PortalUrl}/{newToken}");
        Assert.Equal(HttpStatusCode.OK, form.StatusCode);
    }
}
