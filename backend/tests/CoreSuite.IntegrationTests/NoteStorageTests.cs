using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;
using static CoreSuite.IntegrationTests.SignedCloseKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 63 through the API: what HR types is not readable in the database and reads back as before.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class NoteStorageTests(ApiFactory factory)
{
    private const string Secret = "SECRET-NOTE";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>The candidate's row and history rows exactly as stored, every column.</summary>
    private Task<string> StoredAsync(Guid id) => factory.QueryAsync(async db => string.Join('\n', await db.Database.SqlQuery<string>(
        $"""
        SELECT to_jsonb(c)::text AS "Value" FROM hr.candidates c WHERE id = {id}
        UNION ALL SELECT to_jsonb(a)::text FROM hr.audit_logs a WHERE entity_id = {id}
        """).ToListAsync()));

    private static async Task<CandidateDetail> DetailAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;

    [Fact]
    [Trait("AC", "AC-63.1")]
    [Trait("AC", "AC-63.2")]
    public async Task A_request_for_changes_is_stored_encrypted_and_shown_on_the_page_the_form_and_the_email()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, Modules.Hr.Candidates.CandidateStatus.PendingReview);
        var note = $"{Secret} {Guid.NewGuid():N}";
        var sentBefore = factory.EmailSender.Sent.Count;

        using var capture = factory.Logs.Start();
        using var response = await PostReviewAsync(admin, id, RequestChanges, new { reason = note });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var decision = (await response.Content.ReadFromJsonAsync<RequestChangesResponse>())!;
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.AllText.Contains(note, StringComparison.Ordinal));
        Assert.DoesNotContain(Secret, await StoredAsync(id), StringComparison.Ordinal);
        var detail = await DetailAsync(admin, id);
        Assert.Equal(note, detail.ReviewNote);
        Assert.Equal(note, detail.History[^1].Reason);
        Assert.Contains(note, Assert.Single(factory.EmailSender.Sent.Skip(sentBefore)).Body, StringComparison.Ordinal);
        using var anonymous = factory.CreateClient();
        var token = decision.Link.SubmissionUrl![(decision.Link.SubmissionUrl!.LastIndexOf('/') + 1)..];
        Assert.Equal(note, (await anonymous.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!.ReviewNote);
    }

    [Theory]
    [Trait("AC", "AC-63.1")]
    [Trait("AC", "AC-63.2")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_closing_is_stored_encrypted_before_and_after_signing(bool afterSigning)
    {
        using var admin = await AdminAsync();
        var id = afterSigning
            ? (await factory.ContractSignedAsync(admin)).Id
            : (await factory.NewCandidateInAsync(admin, Modules.Hr.Candidates.CandidateStatus.Invited)).Id;
        var note = $"{Secret} {Guid.NewGuid():N}";

        using var capture = factory.Logs.Start();
        using var response = await CloseWithAsync(admin, id, afterSigning ? Withdrawal(note: note) : new { reason = note });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(factory.Logs.Entries, entry => entry.AllText.Contains(note, StringComparison.Ordinal));
        Assert.DoesNotContain(Secret, await StoredAsync(id), StringComparison.Ordinal);
        var detail = await DetailAsync(admin, id);
        Assert.Equal(note, detail.ReviewNote);
        Assert.Contains(note, Assert.Single(detail.History, entry => entry.Action == CandidateAuditActions.Closed).Reason!, StringComparison.Ordinal);
    }

    public static TheoryData<string, string> LongNotes() => new()
    {
        { "request-changes", new string('漢', 1000) },
        { "request-changes", string.Concat(Enumerable.Repeat("Māori ō ", 125)).TrimEnd() + "!" },
        { "request-changes", string.Concat(Enumerable.Repeat("🙂", 500)) },
        { "close", new string('漢', 1000) },
        { "close", string.Concat(Enumerable.Repeat("Māori ō ", 125)).TrimEnd() + "!" },
        { "close", string.Concat(Enumerable.Repeat("🙂", 500)) },
    };

    [Theory]
    [Trait("AC", "AC-63.3")]
    [MemberData(nameof(LongNotes))]
    public async Task A_note_of_1000_characters_is_read_back_unchanged_and_a_longer_one_is_refused(string transition, string note)
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, Modules.Hr.Candidates.CandidateStatus.PendingReview);
        Assert.Equal(1000, note.Length);

        using var longer = await PostReviewAsync(admin, id, transition, new { reason = note + "x" });
        using var response = await PostReviewAsync(admin, id, transition, new { reason = note });

        Assert.Equal(HttpStatusCode.BadRequest, longer.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await DetailAsync(admin, id);
        Assert.Equal(note, detail.ReviewNote);
        Assert.Equal(note, detail.History[^1].Reason);
    }

    [Fact]
    [Trait("AC", "AC-63.5")]
    public async Task The_pay_amounts_of_an_approval_are_stored_encrypted_and_the_page_shows_none()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: true);
        using var anonymous = factory.CreateClient();
        (await PostSubmitAsync(anonymous, token)).Dispose();

        using var response = await admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/approve", new { payRate = 30m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Pay rate changed from $25.50 to $30.00.", (await factory.AuditLogsAsync(id))[^1].Reason);
        Assert.DoesNotContain("Pay rate changed", await StoredAsync(id), StringComparison.Ordinal);
        Assert.Equal("Pay rate changed.", (await DetailAsync(admin, id)).History[^1].Reason);
    }

    [Fact]
    [Trait("AC", "AC-63.6")]
    public async Task A_fixed_history_text_stays_readable_in_the_database()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();

        await EmployeeSiteKit.AssignOkAsync(admin, employee.Id, site.Id);

        Assert.Equal(site.Name, await factory.QueryAsync(db => db.Database
            .SqlQuery<string>($"""SELECT reason AS "Value" FROM hr.audit_logs WHERE entity_id = {employee.Id} AND action = 'SiteAssigned'""").SingleAsync()));
    }

    [Fact]
    [Trait("AC", "AC-63.2")]
    public async Task The_export_holds_the_readable_note_and_history_under_the_same_columns()
    {
        var company = await factory.NewExportCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        var (id, _) = await factory.NewCandidateInAsync(company.Client, Modules.Hr.Candidates.CandidateStatus.Invited);
        using (var closed = await CloseAsync(company.Client, id, Secret))
        {
            closed.EnsureSuccessStatusCode();
        }

        var export = await factory.ExportAsync(company);

        var candidate = export.Rows("candidates").Single(row => row.GetProperty("id").GetGuid() == id);
        Assert.Equal(Secret, candidate.GetProperty("review_note").GetString());
        Assert.False(candidate.TryGetProperty("review_note_encrypted", out _));
        var entry = export.Rows("audit_logs").Single(row => row.GetProperty("entity_id").GetGuid() == id && row.GetProperty("action").GetString() == "Closed");
        Assert.Equal(Secret, entry.GetProperty("reason").GetString());
        Assert.False(entry.TryGetProperty("reason_encrypted", out _));
        var readme = System.Text.Encoding.UTF8.GetString(export["README.txt"]);
        Assert.Contains("review_note_encrypted", readme, StringComparison.Ordinal);
        Assert.Contains("reason_encrypted", readme, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-63.4")]
    public async Task An_encrypted_note_copied_to_another_row_or_column_is_not_accepted()
    {
        using var admin = await AdminAsync();
        var ids = new List<Guid>();
        for (var i = 0; i < 2; i++)
        {
            var id = (await CreateAsync(admin)).Candidate.Id;
            using var closed = await CorrectionKit.CloseAsync(admin, id, $"Note {i}.");
            Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
            ids.Add(id);
        }

        var (victim, other) = (ids[0], ids[1]);
        var note = await StoredAsync($"SELECT review_note_encrypted AS \"Value\" FROM hr.candidates WHERE id = '{victim}'");
        var reason = await StoredAsync($"SELECT reason_encrypted AS \"Value\" FROM hr.audit_logs WHERE entity_id = '{victim}' AND action = 'Closed'");
        Task<int> SetNoteAsync(string? value) =>
            factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.candidates SET review_note_encrypted = {value} WHERE id = {victim}"));
        Task<int> SetReasonAsync(string? value) => factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.audit_logs SET reason_encrypted = {value} WHERE entity_id = {victim} AND action = 'Closed'"));
        try
        {
            // Another row of the same column.
            await SetNoteAsync(await StoredAsync($"SELECT review_note_encrypted AS \"Value\" FROM hr.candidates WHERE id = '{other}'"));
            await Assert.ThrowsAnyAsync<CryptographicException>(() => factory.CandidateAsync(victim));
            await SetNoteAsync(note);
            await SetReasonAsync(await StoredAsync($"SELECT reason_encrypted AS \"Value\" FROM hr.audit_logs WHERE entity_id = '{other}' AND action = 'Closed'"));
            await Assert.ThrowsAnyAsync<CryptographicException>(() => factory.AuditLogsAsync(victim));
            // Another column: the candidate's note in the history.
            await SetReasonAsync(note);
            await Assert.ThrowsAnyAsync<CryptographicException>(() => factory.AuditLogsAsync(victim));
        }
        finally
        {
            await SetNoteAsync(note);
            await SetReasonAsync(reason);
        }

        Assert.Equal("Note 0.", (await factory.CandidateAsync(victim)).ReviewNote);
    }

    private Task<string> StoredAsync(string sql) => factory.QueryAsync(db => db.Database
        .SqlQuery<string>(System.Runtime.CompilerServices.FormattableStringFactory.Create(sql)).SingleAsync());
}
