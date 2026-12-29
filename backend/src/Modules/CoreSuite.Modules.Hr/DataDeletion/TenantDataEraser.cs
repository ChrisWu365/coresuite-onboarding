using System.Data.Common;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.DataDeletion;

/// <summary>The HR side of deleting a company that is due (slice 60): the rows through the database function, then the files.</summary>
internal sealed partial class TenantDataEraser(HrDbContext db, IServiceProvider services, ILogger<TenantDataEraser> logger) : ITenantDataEraser
{
    private const int BatchSize = 200;

    public async Task<TenantErasure> EraseAsync(string tenantId, DbTransaction transaction, CancellationToken cancellationToken)
    {
        // The context only lends its command pipeline: the connection and the transaction stay the caller's (as TenantSetup does).
        db.Database.SetDbConnection(transaction.Connection);
        await db.Database.UseTransactionAsync(transaction, cancellationToken);
        // A large company takes longer than the default 30 seconds of a command; the caller sets the server's limit to match.
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
        var deleted = await db.Database
            .SqlQuery<DeletedRows>($"SELECT table_name AS \"Table\", row_count AS \"Count\" FROM hr.delete_due_tenant({tenantId})")
            .ToListAsync(cancellationToken);
        var counts = deleted.ToDictionary(row => row.Table, row => row.Count);
        // Every document names one file, under a key of its own.
        return new TenantErasure(counts, (int)counts["hr.documents"]);
    }

    public Task DeleteFilesAsync(string tenantId, CancellationToken cancellationToken) =>
        TenantScope.RunAsync(services, tenantId, provider => DeleteListedAsync(provider, tenantId, cancellationToken));

    public async Task<int> CountFilesAsync(string tenantId, CancellationToken cancellationToken)
    {
        var count = 0;
        await TenantScope.RunAsync(services, tenantId, async provider =>
            count = await provider.GetRequiredService<HrDbContext>().DeletedFiles.CountAsync(cancellationToken));
        return count;
    }

    // Walks the list in key order, so a file that cannot be deleted stays listed and is passed, not asked for again and again.
    private async Task DeleteListedAsync(IServiceProvider provider, string tenantId, CancellationToken ct)
    {
        var context = provider.GetRequiredService<HrDbContext>();
        var storage = provider.GetRequiredService<IFileStorageService>();
        var after = string.Empty;
        while (true)
        {
            var keys = await context.DeletedFiles.AsNoTracking()
                .Where(file => file.StorageKey.CompareTo(after) > 0)
                .OrderBy(file => file.StorageKey).Select(file => file.StorageKey).Take(BatchSize).ToListAsync(ct);
            if (keys.Count == 0)
            {
                return;
            }

            foreach (var key in keys)
            {
                if (await TryDeleteAsync(storage, tenantId, key, ct))
                {
                    await context.DeletedFiles.Where(file => file.StorageKey == key).ExecuteDeleteAsync(ct);
                }
            }

            after = keys[^1];
        }
    }

    private async Task<bool> TryDeleteAsync(IFileStorageService storage, string tenantId, string key, CancellationToken ct)
    {
        try
        {
            await storage.DeleteAsync(key, ct);
            return true;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            // Already gone.
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFileFailed(tenantId, exception.GetType().Name);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A file of the deleted company {TenantId} could not be deleted ({ExceptionType}).")]
    private partial void LogFileFailed(string tenantId, string exceptionType);

    private sealed record DeletedRows(string Table, long Count);
}
