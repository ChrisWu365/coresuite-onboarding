using CoreSuite.SharedKernel.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>
/// Start-up, after both modules' migrations and before the first request (AC-60.21, AC-60.22). Only <c>deploy/restore.sh</c> makes the
/// marker <c>restore.marker</c>; with it, the list outside the database is applied in one transaction that drops the marker at its end,
/// so a stop inside leaves it for the next start. It runs with the owner's connection: it writes the time of requests, which the
/// application may not. Without the marker a listed company that exists is only reported.
/// </summary>
public static partial class RestoredDatabase
{
    public static async Task ApplyRestoredDeletionsAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        db.UseOwnerConnection(scope.ServiceProvider.GetRequiredService<IConfiguration>());
        var list = scope.ServiceProvider.GetRequiredService<DeletedCompanyList>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(RestoredDatabase));
        var marked = (await db.Database.SqlQuery<bool>($"SELECT to_regclass('restore.marker') IS NOT NULL AS \"Value\"").ToListAsync())[0];
        if (!marked)
        {
            await RestoredDeletions.ReportAsync(db, list, logger);
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var lines = await RestoredDeletions.ReadTrustedAsync(list);
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        await RestoredDeletions.ApplyAsync(db, lines, time.GetUtcNow(), logger);
        await db.Database.ExecuteSqlAsync($"DROP SCHEMA restore CASCADE");
        await transaction.CommitAsync();
        LogApplied(logger, lines.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Restored database: the list of deleted companies ({Lines} entries) was applied.")]
    private static partial void LogApplied(ILogger logger, int lines);
}
