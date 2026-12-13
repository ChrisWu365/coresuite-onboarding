using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmailOutboxAdminKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The history rows an administrator's retry of a failed candidate email leaves (AC-16.12).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class InductionEmailRetryAuditTests(ApiFactory factory) : IAsyncLifetime
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => factory.QueryAsync(db => db.EmailOutbox.Where(job => job.CandidateId != null).ExecuteDeleteAsync());

    private Task<EmailOutboxItem> JobOfAsync(Guid candidateId) =>
        factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(job => job.CandidateId == candidateId));

    [Fact]
    [Trait("AC", "AC-16.12")]
    public async Task Retrying_failed_candidate_jobs_is_written_to_the_candidates_history()
    {
        using var admin = await AdminAsync();
        var (singleId, singleToken) = await factory.ContractSignedAsync(admin, $"{RecordingEmailSender.FailingRecipientMarker}-{Guid.NewGuid():N}@example.com");
        (await factory.SignInductionOkAsync(singleToken, singleId)).Dispose();
        await FailAsync(singleId);
        var singleJob = await JobOfAsync(singleId);

        using var single = await admin.PostAsync(RetryUrl(singleJob.Id), null);

        Assert.Equal(HttpStatusCode.OK, single.StatusCode);
        var entry = Assert.Single(await CandidateRetryAuditAsync(singleId));
        Assert.Equal(singleJob.Id.ToString(), entry.Reason);
        Assert.False(string.IsNullOrEmpty(entry.Actor));

        var (bulkId, bulkToken) = await factory.ContractSignedAsync(admin, $"{RecordingEmailSender.FailingRecipientMarker}-{Guid.NewGuid():N}@example.com");
        (await factory.SignInductionOkAsync(bulkToken, bulkId)).Dispose();
        await FailAsync(bulkId);
        var bulkJob = await JobOfAsync(bulkId);

        using var all = await admin.PostAsync($"{EmailOutboxAdminKit.Url}/retry-failed", null);

        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        var bulk = Assert.Single(await CandidateRetryAuditAsync(bulkId));
        Assert.Equal(bulkJob.Id.ToString(), bulk.Reason);
        Assert.Equal(entry.Actor, bulk.Actor);
    }

    private async Task FailAsync(Guid candidateId)
    {
        var now = DateTimeOffset.UtcNow;
        for (var attempt = 1; attempt <= EmailOutboxItem.MaxAttempts; attempt++)
        {
            await factory.ProcessAsync(now.AddHours(attempt * 2));
        }

        Assert.Equal(EmailOutboxStatus.Failed, (await JobOfAsync(candidateId)).Status);
    }

    private Task<List<AuditLog>> CandidateRetryAuditAsync(Guid candidateId) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.CandidateEntity && log.EntityId == candidateId && log.Action == CandidateAuditActions.EmailRetried)
            .ToListAsync());
}
