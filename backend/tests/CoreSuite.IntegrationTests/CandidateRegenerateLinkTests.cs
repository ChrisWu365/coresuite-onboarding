using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateRegenerateLinkTests(ApiFactory factory)
{
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<T> QueryAsync<T>(Func<HrDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.TenantDb());
    }

    [Fact]
    [Trait("AC", "AC-45.21")]
    public async Task Regenerate_invalidates_the_old_hash_and_returns_a_new_link()
    {
        using var client = await AdminAsync();
        var email = UniqueEmail();
        var created = await CreateAsync(client, email);
        var oldToken = TokenOf(created);
        var before = DateTimeOffset.UtcNow;

        using var response = await client.PostAsJsonAsync($"{CandidatesUrl}/{created.Candidate.Id}/link", new { sendEmail = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;
        var newToken = TokenOf(link);
        Assert.NotEqual(oldToken, newToken);
        Assert.Equal(created.Candidate.Id, link.Candidate.Id);
        Assert.Equal(CandidateStatus.Invited, link.Candidate.Status);
        Assert.InRange(link.ExpiresAt, before.AddDays(7) - ClockTolerance, DateTimeOffset.UtcNow.AddDays(7) + ClockTolerance);
        Assert.True(link.ExpiresAt >= created.ExpiresAt);

        // Exactly one row matches the new hash and none matches the old one: the old link is dead.
        var newHash = LinkToken.Hash(newToken);
        var oldHash = LinkToken.Hash(oldToken);
        var row = await QueryAsync(db => db.Candidates.AsNoTracking().SingleAsync(candidate => candidate.TokenHash == newHash));
        Assert.Equal(created.Candidate.Id, row.Id);
        Assert.False(await QueryAsync(db => db.Candidates.AnyAsync(candidate => candidate.TokenHash == oldHash)));

        // The new link (not the old one) was emailed, and the regeneration is in the audit trail.
        Assert.Equal(LinkEmailResult.Sent, link.Email);
        var sent = Assert.Single(factory.EmailSender.Sent, message => message.To == email);
        Assert.Contains(link.SubmissionUrl!, sent.Body);
        Assert.DoesNotContain(oldToken, sent.Body);
        var actions = await QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityId == created.Candidate.Id).OrderBy(log => log.OccurredAt).Select(log => log.Action).ToListAsync());
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.LinkRegenerated], actions);
    }
}
