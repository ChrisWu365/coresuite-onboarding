using System.Diagnostics;
using Xunit.Abstractions;

namespace CoreSuite.IntegrationTests;

/// <summary>AC-63.15: 2,000 people and 50,000 history rows, of which 5,000 personal, and 1,500 candidate notes.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class NoteEncryptionSpeedTests(ApiFactory factory, ITestOutputHelper output)
{
    [Fact]
    [Trait("AC", "AC-63.15")]
    public async Task The_change_of_a_large_company_takes_under_thirty_seconds()
    {
        await using var database = await NoteDatabase.CreateAsync(factory);
        var ids = Enumerable.Range(0, 2000).Select(_ => Guid.CreateVersion7()).ToArray();
        var emails = ids.Select(id => database.Protector.Protect($"{id:N}@example.com", $"hr.candidates.email|{id:D}")).ToArray();
        var fingerprints = ids.Select(id => database.Protector.Fingerprint($"{id:N}@example.com", "email")).ToArray();
        await database.ExecuteAsync(
            """
            INSERT INTO hr.candidates (email_fingerprint, id, tenant_id, full_name, position_title, email, status, token_hash, token_expires_at, review_note, created_at, updated_at)
            SELECT p.fingerprint, p.id, @tenant, 'Old Row', 'Cook', p.email, 'Closed', replace(p.id::text, '-', '') || replace(p.id::text, '-', ''), now(),
                   CASE WHEN p.n <= 1500 THEN repeat('A note of HR. ', 10) END, now(), now()
            FROM unnest(@ids, @emails, @fingerprints) WITH ORDINALITY AS p(id, email, fingerprint, n)
            """,
            ("tenant", database.CompanyA), ("ids", ids), ("emails", emails), ("fingerprints", fingerprints));
        await database.ExecuteAsync(
            """
            INSERT INTO hr.audit_logs (id, tenant_id, entity_type, entity_id, action, reason, actor, occurred_at)
            SELECT gen_random_uuid(), @tenant, 'Candidate', @entity,
                   CASE WHEN n % 10 = 0 THEN 'ChangesRequested' ELSE 'StepSaved' END,
                   CASE WHEN n % 10 = 0 THEN repeat('A note of HR. ', 10) ELSE 'Identity' END, 'hr', now()
            FROM generate_series(1, 50000) AS n
            """,
            ("tenant", database.CompanyA), ("entity", ids[0]));

        var watch = Stopwatch.StartNew();
        await database.ConvertAsync(database.CompanyA, database.Protector);
        var conversion = watch.Elapsed;
        watch.Restart();
        await database.CleanUpAsync();
        var cleanUp = watch.Elapsed;
        watch.Restart();
        await database.StartAsync();
        var again = watch.Elapsed;

        output.WriteLine($"Conversion {conversion.TotalSeconds:F2} s; VACUUM {cleanUp.TotalSeconds:F2} s; a second start {again.TotalSeconds:F2} s");
        Assert.Equal(1500, await database.CountAsync("SELECT count(*) FROM hr.candidates WHERE review_note_encrypted IS NOT NULL AND review_note IS NULL"));
        Assert.Equal(5000, await database.CountAsync("SELECT count(*) FROM hr.audit_logs WHERE reason_encrypted IS NOT NULL AND reason IS NULL"));
        Assert.True(conversion + cleanUp < TimeSpan.FromSeconds(30), $"{conversion} + {cleanUp}");
    }
}
