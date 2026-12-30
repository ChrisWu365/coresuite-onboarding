using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Encryption;

/// <summary>
/// Removes the old plain copies that <see cref="NoteEncryption"/> left behind: <c>VACUUM FULL</c> writes the two tables into new
/// files without the dead rows, and <c>ANALYZE</c> replaces the planner's sample values, which hold texts too. It runs while the
/// marker (the comment on <c>hr.audit_logs</c>) is there, so a failed or interrupted one is tried again at the next start. A
/// failure does not stop the start: the notes are encrypted already.
/// </summary>
internal static partial class NoteCleanUp
{
    private const string Marker = "clean-up of plain notes pending";

    private const string MarkedTable = "hr.audit_logs";

    public static async Task RunAsync(HrDbContext db, ILogger logger, CancellationToken ct)
    {
        // Reads the system catalogue only: the table name is a parameter value, no row of the table is read.
        var comment = await db.Database.SqlQuery<string?>($"""SELECT obj_description(to_regclass({MarkedTable}), 'pg_class') AS "Value" """).SingleAsync(ct);
        if (comment != Marker)
        {
            return;
        }

        var watch = Stopwatch.StartNew();
        try
        {
            // One connection for all statements, so that the limits hold for them.
            await db.Database.OpenConnectionAsync(ct);
            // Longer than statement_timeout, so that the server ends a slow statement and names why.
            db.Database.SetCommandTimeout(TimeSpan.FromSeconds(70));
            // Within the 180 s the deploy waits for a healthy api. VACUUM FULL needs the table alone, which a running backup prevents.
            await db.Database.ExecuteSqlAsync($"SET lock_timeout = '10s'", ct);
            await db.Database.ExecuteSqlAsync($"SET statement_timeout = '60s'", ct);
            await db.Database.ExecuteSqlAsync($"VACUUM (FULL, ANALYZE) hr.candidates", ct);
            await db.Database.ExecuteSqlAsync($"VACUUM (FULL, ANALYZE) hr.audit_logs", ct);
            await db.Database.ExecuteSqlAsync($"COMMENT ON TABLE hr.audit_logs IS NULL", ct);
            Cleaned(logger, watch.ElapsedMilliseconds);
        }
        catch (DbException exception)
        {
            Failed(logger, exception.GetType().Name, exception.SqlState);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed the old copies of the encrypted notes in {ElapsedMs} ms.")]
    private static partial void Cleaned(ILogger logger, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The old copies of the encrypted notes are not removed yet ({Failure}, SQLSTATE {SqlState}). The next start tries again.")]
    private static partial void Failed(ILogger logger, string failure, string? sqlState);
}
