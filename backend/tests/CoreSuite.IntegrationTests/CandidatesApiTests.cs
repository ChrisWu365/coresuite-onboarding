using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

[Collection(SharedApiDefinition.Name)]
public class CandidatesApiTests(ApiFactory factory)
{
    public const string CandidatesUrl = "/api/admin/candidates";

    public static readonly FilledDetails Submission = new(
        new DateOnly(1990, 5, 17), "021 555 0100", "1 Queen Street, Auckland", "Alex Doe", "021 555 0199", "Partner");

    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);

    /// <summary>The database is shared by the whole collection, so every test uses its own address.</summary>
    public static string UniqueEmail(string prefix = "jane") => $"{prefix}-{Guid.NewGuid():N}@example.com";

    public static async Task<CandidateLinkResponse> CreateAsync(
        HttpClient client, string? email = null, bool sendEmail = false, string fullName = "Jane Doe")
    {
        using var response = await client.PostAsJsonAsync(
            CandidatesUrl, new { fullName, email = email ?? UniqueEmail(), positionTitle = "Site Manager", payRate = 25.5m, sendEmail });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;
    }

    /// <summary>Moves a candidate through the entity (the review endpoints arrive in a later cycle).</summary>
    internal static async Task ChangeAsync(ApiFactory factory, Guid id, Action<Candidate> change)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        change(await db.Candidates.SingleAsync(candidate => candidate.Id == id));
        await db.SaveChangesAsync();
    }

    public static string TokenOf(CandidateLinkResponse link)
    {
        const string Prefix = ApiFactory.SpaOrigin + "/apply/";
        Assert.StartsWith(Prefix, link.SubmissionUrl);
        return link.SubmissionUrl[Prefix.Length..];
    }

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<T> QueryAsync<T>(Func<HrDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<HrDbContext>());
    }

    [Fact]
    public async Task Create_returns_201_with_a_draft_candidate_and_a_one_time_link()
    {
        using var client = await AdminAsync();
        var email = UniqueEmail();
        var before = DateTimeOffset.UtcNow;

        using var response = await client.PostAsJsonAsync(
            CandidatesUrl, new { fullName = "  Jane Doe  ", email = $" {email} ", positionTitle = " Site Manager ", payRate = 25.5m, sendEmail = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        var link = JsonSerializer.Deserialize<CandidateLinkResponse>(json, JsonSerializerOptions.Web)!;
        Assert.NotEqual(Guid.Empty, link.Candidate.Id);
        Assert.Equal("Jane Doe", link.Candidate.FullName);
        Assert.Equal(email, link.Candidate.Email);
        Assert.Equal("Site Manager", link.Candidate.PositionTitle);
        Assert.Equal(CandidateStatus.Draft, link.Candidate.Status);
        // The status travels as the enum name, not as a number.
        Assert.Contains("\"status\":\"Draft\"", json);
        Assert.Null(link.Candidate.SubmittedAt);
        Assert.False(link.EmailSent);
        Assert.EndsWith($"{CandidatesUrl}/{link.Candidate.Id}", response.Headers.Location!.AbsolutePath);

        // Expiry is seven days from now, in UTC, and the same in both places it is reported.
        Assert.Equal(TimeSpan.Zero, link.ExpiresAt.Offset);
        Assert.InRange(link.ExpiresAt, before.AddDays(7) - ClockTolerance, DateTimeOffset.UtcNow.AddDays(7) + ClockTolerance);
        Assert.Equal(link.ExpiresAt, link.Candidate.TokenExpiresAt);

        // The link carries a 32-byte base64url token; the database keeps only its SHA-256 hash.
        var token = TokenOf(link);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
        var row = await QueryAsync(db => db.Candidates.AsNoTracking().SingleAsync(candidate => candidate.Id == link.Candidate.Id));
        Assert.Equal(CandidateToken.Hash(token), row.TokenHash);
        Assert.Matches("^[0-9a-f]{64}$", row.TokenHash);
        Assert.Equal(CandidateStatus.Draft, row.Status);
        Assert.InRange(row.TokenExpiresAt, link.ExpiresAt - TimeSpan.FromMilliseconds(1), link.ExpiresAt + TimeSpan.FromMilliseconds(1));
        Assert.True(Guid.TryParse(row.CreatedBy, out _));
        Assert.DoesNotContain(token, json.Replace(link.SubmissionUrl, string.Empty));
    }

    [Fact]
    public async Task Create_writes_one_audit_row_with_the_admin_as_actor()
    {
        using var client = await AdminAsync();
        var before = DateTimeOffset.UtcNow;

        var link = await CreateAsync(client);

        var logs = await QueryAsync(db => db.AuditLogs.AsNoTracking().Where(log => log.EntityId == link.Candidate.Id).ToListAsync());
        var log = Assert.Single(logs);
        var row = await QueryAsync(db => db.Candidates.AsNoTracking().SingleAsync(candidate => candidate.Id == link.Candidate.Id));
        Assert.Equal(AuditLog.CandidateEntity, log.EntityType);
        Assert.Equal(CandidateAuditActions.Created, log.Action);
        Assert.Null(log.FromStatus);
        Assert.Equal("Draft", log.ToStatus);
        Assert.Null(log.Reason);
        Assert.True(Guid.TryParse(log.Actor, out _));
        Assert.Equal(row.CreatedBy, log.Actor);
        Assert.InRange(log.OccurredAt, before - ClockTolerance, DateTimeOffset.UtcNow + ClockTolerance);
    }

    [Fact]
    public async Task List_is_newest_first_and_filters_by_status()
    {
        using var client = await AdminAsync();
        var older = (await CreateAsync(client)).Candidate;
        var newer = (await CreateAsync(client)).Candidate;
        var submitted = (await CreateAsync(client)).Candidate;
        await ChangeAsync(factory, submitted.Id, candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow));

        var all = (await client.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!;
        var drafts = (await client.GetFromJsonAsync<List<CandidateSummary>>($"{CandidatesUrl}?status=Draft"))!;
        var submittedOnly = (await client.GetFromJsonAsync<List<CandidateSummary>>($"{CandidatesUrl}?status=Submitted"))!;
        var approved = (await client.GetFromJsonAsync<List<CandidateSummary>>($"{CandidatesUrl}?status=Approved"))!;

        Assert.True(all.FindIndex(row => row.Id == submitted.Id) < all.FindIndex(row => row.Id == newer.Id));
        Assert.True(all.FindIndex(row => row.Id == newer.Id) < all.FindIndex(row => row.Id == older.Id));
        Assert.Equal(all.OrderByDescending(row => row.CreatedAt).Select(row => row.CreatedAt), all.Select(row => row.CreatedAt));
        // Rows come back decrypted.
        Assert.Equal(older.Email, all.Single(row => row.Id == older.Id).Email);

        Assert.Contains(drafts, row => row.Id == older.Id);
        Assert.Contains(drafts, row => row.Id == newer.Id);
        Assert.DoesNotContain(drafts, row => row.Id == submitted.Id);
        Assert.All(drafts, row => Assert.Equal(CandidateStatus.Draft, row.Status));
        Assert.Contains(submittedOnly, row => row.Id == submitted.Id);
        Assert.All(submittedOnly, row => Assert.Equal(CandidateStatus.Submitted, row.Status));
        Assert.NotNull(submittedOnly.Single(row => row.Id == submitted.Id).SubmittedAt);
        Assert.DoesNotContain(approved, row => row.Id == older.Id || row.Id == newer.Id || row.Id == submitted.Id);
    }

    [Fact]
    public async Task Get_returns_the_detail_with_decrypted_fields_and_history()
    {
        using var client = await AdminAsync();
        var email = UniqueEmail();
        var created = await CreateAsync(client, email);
        using var regenerated = await client.PostAsJsonAsync($"{CandidatesUrl}/{created.Candidate.Id}/link", new { sendEmail = false });
        Assert.Equal(HttpStatusCode.OK, regenerated.StatusCode);
        await ChangeAsync(factory, created.Candidate.Id, candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow));

        var detail = (await client.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{created.Candidate.Id}"))!;

        Assert.Equal(created.Candidate.Id, detail.Id);
        Assert.Equal("Jane Doe", detail.FullName);
        Assert.Equal(email, detail.Email);
        Assert.Equal("Site Manager", detail.PositionTitle);
        Assert.Equal(CandidateStatus.Submitted, detail.Status);
        Assert.NotNull(detail.SubmittedAt);
        Assert.Equal(Submission.DateOfBirth, detail.DateOfBirth);
        Assert.Equal(Submission.Phone, detail.Phone);
        Assert.Equal(Submission.Address, detail.Address);
        Assert.Equal(Submission.EmergencyContactName, detail.EmergencyContactName);
        Assert.Equal(Submission.EmergencyContactPhone, detail.EmergencyContactPhone);
        Assert.Equal(Submission.EmergencyContactRelationship, detail.EmergencyContactRelationship);
        Assert.Null(detail.ReviewNote);
        Assert.Null(detail.ConvertedEmployeeId);
        Assert.True(detail.UpdatedAt >= detail.CreatedAt);

        // Oldest first: the creation, then the regenerated link (which is not a status change).
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.LinkRegenerated], detail.History.Select(entry => entry.Action));
        Assert.Null(detail.History[0].FromStatus);
        Assert.Equal("Draft", detail.History[0].ToStatus);
        Assert.Null(detail.History[1].FromStatus);
        Assert.Null(detail.History[1].ToStatus);
        Assert.All(detail.History, entry => Assert.True(Guid.TryParse(entry.Actor, out _)));
        Assert.True(detail.History[1].OccurredAt >= detail.History[0].OccurredAt);
    }

    [Fact]
    public async Task A_new_candidate_has_no_personal_details_yet()
    {
        using var client = await AdminAsync();
        var created = await CreateAsync(client);

        var detail = (await client.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{created.Candidate.Id}"))!;

        Assert.Equal(CandidateStatus.Draft, detail.Status);
        Assert.Null(detail.DateOfBirth);
        Assert.Null(detail.Phone);
        Assert.Null(detail.Address);
        Assert.Null(detail.EmergencyContactName);
        Assert.Null(detail.SubmittedAt);
        Assert.Single(detail.History);
    }

    [Fact]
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
        Assert.Equal(CandidateStatus.Draft, link.Candidate.Status);
        Assert.InRange(link.ExpiresAt, before.AddDays(7) - ClockTolerance, DateTimeOffset.UtcNow.AddDays(7) + ClockTolerance);
        Assert.True(link.ExpiresAt >= created.ExpiresAt);

        // Exactly one row matches the new hash and none matches the old one: the old link is dead.
        var newHash = CandidateToken.Hash(newToken);
        var oldHash = CandidateToken.Hash(oldToken);
        var row = await QueryAsync(db => db.Candidates.AsNoTracking().SingleAsync(candidate => candidate.TokenHash == newHash));
        Assert.Equal(created.Candidate.Id, row.Id);
        Assert.False(await QueryAsync(db => db.Candidates.AnyAsync(candidate => candidate.TokenHash == oldHash)));

        // The new link (not the old one) was emailed, and the regeneration is in the audit trail.
        Assert.True(link.EmailSent);
        var sent = Assert.Single(factory.EmailSender.Sent, message => message.To == email);
        Assert.Contains(link.SubmissionUrl, sent.Body);
        Assert.DoesNotContain(oldToken, sent.Body);
        var actions = await QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityId == created.Candidate.Id).OrderBy(log => log.OccurredAt).Select(log => log.Action).ToListAsync());
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.LinkRegenerated], actions);
    }
}
