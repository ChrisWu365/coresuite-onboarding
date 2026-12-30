using System.Security.Cryptography;
using CoreSuite.Modules.Hr;
using CoreSuite.SharedKernel;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CoreSuite.IntegrationTests;

/// <summary>The start-up change of slice 63: the notes of rows from before it are encrypted (AC-63.8 to AC-63.14).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class NoteEncryptionTests(ApiFactory factory)
{
    private const string Marker = "PLAINMARKER";

    private const string HistorySql =
        "SELECT id::text || '|' || entity_type || '|' || entity_id || '|' || actor || '|' || occurred_at::text || '|' || action || '|' "
        + "|| coalesce(from_status, '') || '|' || coalesce(to_status, '') FROM hr.audit_logs ORDER BY id";

    private const string CandidateStampSql = "SELECT id::text || '|' || updated_at::text || '|' || coalesce(updated_by, '') FROM hr.candidates ORDER BY id";

    private const string EmployeeVersionSql = "SELECT id::text || '|' || xmin::text FROM hr.employees ORDER BY id";

    private const string CipherSql = "SELECT id::text || '|' || reason_encrypted FROM hr.audit_logs WHERE reason_encrypted IS NOT NULL ORDER BY id";

    private const string PlainCountSql = "SELECT count(*) FROM hr.audit_logs WHERE reason IS NOT NULL";

    private const string SealedCountSql = "SELECT count(*) FROM hr.audit_logs WHERE reason_encrypted IS NOT NULL";

    private const string MarkerSql = "SELECT count(*) FROM pg_description WHERE description = 'clean-up of plain notes pending'";

    private static readonly string[] Personal = ["ChangesRequested", "Closed", "Rejected", "EmployeeActivated", "Approved", "SomethingUnknown"];

    private static readonly string[] Fixed =
    [
        "StepSaved", "DocumentUploaded", "SiteAssigned", "Activated", "ConvertedToEmployee", "ReviewStarted", "EmailRetried", "HsAssigned",
        "EmployeeImported", "OffboardingStarted", "HsDocumentPublished", "ContractTemplateCreated", "EmailTemplateUpdated", "RightToWorkUpdated",
    ];

    private static string TextOf(string action, string tenant) => $"{Marker} {action} Māori 过敏 {tenant}";

    private static Task<Dictionary<Guid, string?>> ReasonsAsync(NoteDatabase database, string tenant) => database.ReadAsync(tenant,
        async db => (await db.AuditLogs.AsNoTracking().ToListAsync()).ToDictionary(log => log.Id, log => log.Reason));

    private static async Task<(Guid Candidate, Dictionary<Guid, (string Action, string Text)> History)> SeedAsync(NoteDatabase database, string tenant)
    {
        var candidate = await database.AddCandidateAsync(tenant, TextOf("note", tenant));
        await database.AddEmployeeAsync(tenant, await database.AddCandidateAsync(tenant, note: null));
        var history = new Dictionary<Guid, (string, string)>();
        foreach (var action in Personal.Concat(Fixed))
        {
            var text = TextOf(action, tenant);
            history[await database.AddHistoryAsync(tenant, candidate, action, text)] = (action, text);
        }

        return (candidate, history);
    }

    [Fact]
    [Trait("AC", "AC-63.5")]
    [Trait("AC", "AC-63.8")]
    [Trait("AC", "AC-63.9")]
    [Trait("AC", "AC-63.10")]
    [Trait("AC", "AC-63.12")]
    [Trait("AC", "AC-63.1")]
    public async Task Old_notes_and_personal_history_texts_are_encrypted_per_company_and_nothing_else_changes()
    {
        await using var database = await NoteDatabase.CreateAsync(factory);
        var a = await SeedAsync(database, database.CompanyA);
        var b = await SeedAsync(database, database.CompanyB);
        var history = await database.StringsAsync(HistorySql);
        var candidates = await database.StringsAsync(CandidateStampSql);
        var employees = await database.StringsAsync(EmployeeVersionSql);

        // One company's run changes no row of the other.
        await database.ConvertAsync(database.CompanyA, database.Protector);
        Assert.Equal(Personal.Length + Fixed.Length, await database.CountAsync($"{PlainCountSql} AND tenant_id = @t", ("t", database.CompanyB)));
        Assert.Equal(1, await database.CountAsync("SELECT count(*) FROM hr.candidates WHERE review_note IS NOT NULL AND tenant_id = @t", ("t", database.CompanyB)));
        Assert.Equal(Fixed.Length, await database.CountAsync($"{PlainCountSql} AND tenant_id = @t", ("t", database.CompanyA)));

        using (factory.Logs.Start())
        {
            await database.StartAsync();
            Assert.Contains(factory.Logs.Entries, entry => entry.Message.StartsWith("Encrypted ", StringComparison.Ordinal));
            Assert.DoesNotContain(factory.Logs.Entries, entry => entry.AllText.Contains(Marker, StringComparison.Ordinal));
        }

        Assert.Equal(0, await database.CountAsync("SELECT count(*) FROM hr.candidates WHERE review_note IS NOT NULL"));
        Assert.Equal(2, await database.CountAsync("SELECT count(*) FROM hr.candidates WHERE review_note_encrypted IS NOT NULL"));
        Assert.Equal(2 * Fixed.Length, await database.CountAsync(PlainCountSql));
        Assert.Equal(2 * Personal.Length, await database.CountAsync(SealedCountSql));
        Assert.Equal(0, await database.CountAsync("SELECT count(*) FROM hr.audit_logs t WHERE reason IS NOT NULL AND reason_encrypted IS NOT NULL"));
        foreach (var (tenant, seeded) in new[] { (database.CompanyA, a), (database.CompanyB, b) })
        {
            var reasons = await ReasonsAsync(database, tenant);
            Assert.All(seeded.History, row => Assert.Equal(row.Value.Text, reasons[row.Key]));
            Assert.Equal(TextOf("note", tenant), await database.ReadAsync(tenant,
                async db => (await db.Candidates.SingleAsync(row => row.Id == seeded.Candidate)).ReviewNote));
            var readable = await database.StringsAsync($"SELECT action FROM hr.audit_logs WHERE reason IS NOT NULL AND tenant_id = '{tenant}'");
            Assert.Equal(Fixed.Order(StringComparer.Ordinal), readable.Order(StringComparer.Ordinal));
        }

        Assert.Equal(history, await database.StringsAsync(HistorySql));
        Assert.Equal(candidates, await database.StringsAsync(CandidateStampSql));
        Assert.Equal(employees, await database.StringsAsync(EmployeeVersionSql));

        var sealedTexts = await database.StringsAsync(CipherSql);
        var versions = await database.StringsAsync("SELECT id::text || '|' || xmin::text FROM hr.candidates UNION ALL SELECT id::text || '|' || xmin::text FROM hr.audit_logs ORDER BY 1");

        await database.StartAsync();

        Assert.Equal(sealedTexts, await database.StringsAsync(CipherSql));
        Assert.Equal(versions, await database.StringsAsync("SELECT id::text || '|' || xmin::text FROM hr.candidates UNION ALL SELECT id::text || '|' || xmin::text FROM hr.audit_logs ORDER BY 1"));
    }

    [Fact]
    [Trait("AC", "AC-63.9")]
    public async Task A_stop_after_the_first_batch_loses_nothing_and_the_next_start_finishes_without_encrypting_twice()
    {
        const int rows = 1200;
        await using var database = await NoteDatabase.CreateAsync(factory);
        var candidate = await database.AddCandidateAsync(database.CompanyA, note: null);
        await database.ExecuteAsync(
            """
            INSERT INTO hr.audit_logs (id, tenant_id, entity_type, entity_id, action, reason, actor, occurred_at)
            SELECT gen_random_uuid(), @tenant, 'Candidate', @entity, 'ChangesRequested', 'PLAINMARKER ' || n, 'hr', now() FROM generate_series(1, @rows) AS n
            """,
            ("tenant", database.CompanyA), ("entity", candidate), ("rows", rows));
        const string texts = "SELECT id::text || '|' || reason FROM hr.audit_logs ORDER BY id";
        var before = await database.StringsAsync(texts);

        await Assert.ThrowsAsync<InvalidOperationException>(() => database.ConvertAsync(database.CompanyA, new FailingProtector(database.Protector, 700)));

        Assert.Equal(500, await database.CountAsync(SealedCountSql));
        Assert.Equal(700, await database.CountAsync(PlainCountSql));
        Assert.Equal(1, await database.CountAsync(MarkerSql));
        var first = await database.StringsAsync(CipherSql);

        await database.StartAsync();

        Assert.Equal(rows, await database.CountAsync(SealedCountSql));
        Assert.Equal(0, await database.CountAsync(PlainCountSql));
        Assert.Empty(first.Except(await database.StringsAsync(CipherSql)));
        var reasons = await ReasonsAsync(database, database.CompanyA);
        Assert.Equal(before, reasons.Select(row => $"{row.Key}|{row.Value}").Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-63.14")]
    public async Task A_plain_note_written_by_older_code_replaces_the_encrypted_one()
    {
        await using var database = await NoteDatabase.CreateAsync(factory);
        var candidate = await database.AddCandidateAsync(database.CompanyA, "First note.");
        await database.StartAsync();
        await database.ExecuteAsync("UPDATE hr.candidates SET review_note = 'Newer note.' WHERE id = @id", ("id", candidate));

        await database.StartAsync();

        Assert.Equal(0, await database.CountAsync("SELECT count(*) FROM hr.candidates WHERE review_note IS NOT NULL"));
        Assert.Equal("Newer note.", await database.ReadAsync(database.CompanyA, async db => (await db.Candidates.SingleAsync(row => row.Id == candidate)).ReviewNote));
    }

    [Fact]
    [Trait("AC", "AC-63.11")]
    public async Task Another_key_than_the_companys_data_stops_the_start_before_a_note_is_changed()
    {
        await using var database = await NoteDatabase.CreateAsync(factory);
        await SeedAsync(database, database.CompanyA);
        var before = await database.StringsAsync("SELECT coalesce(reason, '') || coalesce(reason_encrypted, '') FROM hr.audit_logs ORDER BY id");
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var other = new AesGcmFieldProtector(Convert.FromBase64String(key));

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => database.ConvertAsync(database.CompanyA, other));
        await using var host = database.Host.WithWebHostBuilder(builder => builder.UseSetting("App:DataEncryptionKey", key));
        var stopped = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        foreach (var message in new[] { refused.Message, stopped.ToString() })
        {
            Assert.Contains("App:DataEncryptionKey", message, StringComparison.Ordinal);
            Assert.Contains(database.CompanyA, message, StringComparison.Ordinal);
            Assert.DoesNotContain(Marker, message, StringComparison.Ordinal);
        }

        Assert.Equal(before, await database.StringsAsync("SELECT coalesce(reason, '') || coalesce(reason_encrypted, '') FROM hr.audit_logs ORDER BY id"));
        Assert.Equal(1, await database.CountAsync("SELECT count(*) FROM hr.candidates WHERE review_note IS NOT NULL"));
        Assert.Equal(0, await database.CountAsync(MarkerSql));
    }

    [Fact]
    [Trait("AC", "AC-63.8")]
    public async Task The_migration_cannot_be_undone_once_a_note_is_encrypted()
    {
        await using var database = await NoteDatabase.CreateAsync(factory);
        await database.AddCandidateAsync(database.CompanyA, "A note.");
        await database.StartAsync();
        await using var db = new HrDbContext(new AsyncLocalMultiTenantContextAccessor<TenantInfo>(),
            new DbContextOptionsBuilder<HrDbContext>().UseNpgsql(factory.OwnerConnectionStringFor(database.Name),
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema)).Options);

        var refused = await Assert.ThrowsAnyAsync<Npgsql.PostgresException>(() => db.GetService<IMigrator>().MigrateAsync("20261229203758_Slice60TenantDeletion"));

        Assert.Contains("encrypted", refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(1, await database.CountAsync("SELECT count(*) FROM hr.candidates WHERE review_note_encrypted IS NOT NULL"));
    }

    /// <summary>Stands for a process that dies while it works: the protector works, then throws.</summary>
    private sealed class FailingProtector(IFieldProtector inner, int failAt) : IFieldProtector
    {
        private int _calls;

        public string Protect(string plaintext, string context) =>
            ++_calls >= failAt ? throw new InvalidOperationException("Stopped on purpose.") : inner.Protect(plaintext, context);

        public string Unprotect(string protectedValue, string context) => inner.Unprotect(protectedValue, context);

        public byte[] ProtectBytes(ReadOnlySpan<byte> plaintext, string context) => inner.ProtectBytes(plaintext, context);

        public byte[] UnprotectBytes(ReadOnlySpan<byte> protectedBytes, string context) => inner.UnprotectBytes(protectedBytes, context);

        public string Fingerprint(string value, string purpose) => inner.Fingerprint(value, purpose);
    }
}
