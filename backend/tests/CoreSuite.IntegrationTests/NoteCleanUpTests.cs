using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace CoreSuite.IntegrationTests;

/// <summary>AC-63.13: after the change the old texts are in neither the tables' files nor the planner's statistics.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class NoteCleanUpTests(ApiFactory factory)
{
    private const string Text = "OLDNOTE-ON-DISK";

    private const string MarkerSql = "SELECT count(*) FROM pg_description WHERE objoid = 'hr.audit_logs'::regclass AND description = 'clean-up of plain notes pending'";

    // The files of the two tables and of their TOAST tables, read from the server's disk.
    private const string InFilesSql = """
        SELECT count(*) FROM pg_class t
        JOIN pg_class c ON c.oid = t.oid OR c.oid = t.reltoastrelid
        WHERE t.oid IN ('hr.candidates'::regclass, 'hr.audit_logs'::regclass)
          AND position(convert_to(@text, 'UTF8') IN pg_read_binary_file(pg_relation_filepath(c.oid))) > 0
        """;

    private const string InStatisticsSql = """
        SELECT count(*) FROM pg_stats WHERE schemaname = 'hr' AND tablename IN ('candidates', 'audit_logs')
          AND concat_ws(' ', most_common_vals::text, histogram_bounds::text) LIKE '%' || @text || '%'
        """;

    private async Task<NoteDatabase> SeededAsync()
    {
        var database = await NoteDatabase.CreateAsync(factory);
        for (var i = 0; i < 20; i++)
        {
            var candidate = await database.AddCandidateAsync(database.CompanyA, $"{Text} note {i}");
            await database.AddHistoryAsync(database.CompanyA, candidate, "ChangesRequested", $"{Text} history {i}");
        }

        await database.ExecuteAsync("ANALYZE hr.candidates");
        await database.ExecuteAsync("ANALYZE hr.audit_logs");
        await database.ExecuteAsync("CHECKPOINT");
        // The check finds the text while it is there, so that it cannot pass for the wrong reason.
        Assert.Equal(2, await database.CountAsync(InFilesSql, ("text", Text)));
        Assert.True(await database.CountAsync(InStatisticsSql, ("text", Text)) >= 2);
        return database;
    }

    private static async Task AssertGoneAsync(NoteDatabase database)
    {
        await database.ExecuteAsync("CHECKPOINT");
        Assert.Equal(0, await database.CountAsync(InFilesSql, ("text", Text)));
        Assert.Equal(0, await database.CountAsync(InStatisticsSql, ("text", Text)));
        Assert.Equal(0, await database.CountAsync(MarkerSql));
    }

    [Fact]
    [Trait("AC", "AC-63.13")]
    public async Task After_the_change_the_files_and_the_statistics_no_longer_hold_the_old_texts()
    {
        await using var database = await SeededAsync();

        await database.StartAsync();

        await AssertGoneAsync(database);
    }

    [Fact]
    [Trait("AC", "AC-63.13")]
    public async Task A_clean_up_that_cannot_get_its_lock_warns_lets_the_start_succeed_and_is_tried_again()
    {
        await using var database = await SeededAsync();
        await using (var backup = await database.OwnerAsync())
        {
            // What a running pg_dump holds.
            await RowSecurityKit.ExecuteAsync(backup, "BEGIN; LOCK TABLE hr.candidates IN ACCESS SHARE MODE");
            using var capture = factory.Logs.Start();
            var watch = Stopwatch.StartNew();

            await database.StartAsync();

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(40), $"{watch.Elapsed}");
            var warning = Assert.Single(factory.Logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Category.EndsWith("NoteCleanUp", StringComparison.Ordinal));
            Assert.Equal("55P03", warning.Values["SqlState"]);
        }

        Assert.Equal(1, await database.CountAsync(MarkerSql));
        Assert.Equal(0, await database.CountAsync("SELECT count(*) FROM hr.candidates WHERE review_note IS NOT NULL"));

        await database.StartAsync();

        await AssertGoneAsync(database);
    }
}
