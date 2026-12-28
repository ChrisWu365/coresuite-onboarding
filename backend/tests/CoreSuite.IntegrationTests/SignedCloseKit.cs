using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CorrectionKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the slice 49 tests: closing a candidate who has signed.</summary>
internal static class SignedCloseKit
{
    public static DateOnly NzToday() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland")).DateTime);

    public static object Withdrawal(DateOnly? toldOn = null, string by = "Phone", string? note = null) =>
        new { outcome = "Withdrew", toldOn = toldOn ?? NzToday(), toldBy = by, note };

    public static async Task<CandidateDetail> CloseOkAsync(HttpClient client, Guid id, object body)
    {
        using var response = await CloseWithAsync(client, id, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CandidateDetail>())!;
    }

    public static async Task<string?> ClosingReasonAsync(this ApiFactory factory, Guid candidateId) =>
        Assert.Single(await factory.AuditLogsAsync(candidateId), log => log.Action == CandidateAuditActions.Closed).Reason;

    public static Task<List<EmailOutboxItem>> CandidateJobsAsync(this ApiFactory factory, Guid candidateId) =>
        factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().Where(job => job.CandidateId == candidateId).ToListAsync());
}
