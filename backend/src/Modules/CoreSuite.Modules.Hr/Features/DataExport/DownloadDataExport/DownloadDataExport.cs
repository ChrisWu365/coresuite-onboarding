using System.Data;
using System.Globalization;
using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.DataExport.DownloadDataExport;

/// <summary>
/// Sends the ZIP file of a confirmed export. A failure before the first byte is returned; after it the connection is cut off,
/// never ended properly, so that nobody takes a part for the whole (AC-51.16, AC-51.17).
/// </summary>
public sealed partial class DownloadDataExportHandler(
    HrDbContext db, IEnumerable<ITenantExportSource> sources, IFileStorageService storage, ExportRuntime runtime,
    IDataExportMembers members, IServiceScopeFactory scopes, ILogger<DownloadDataExportHandler> logger)
{
    /// <summary>Writes the ZIP file to the response; a failure is returned only before the first byte.</summary>
    public async Task<Result> HandleAsync(Guid id, HttpContext http, CancellationToken ct)
    {
        // The middleware checked it; its account and stamp are checked again while the download runs.
        if (runtime.Tickets.Read(http.Request, id) is not { } ticket)
        {
            return Result.Failure(DataExportErrors.TicketInvalid);
        }

        var export = await db.DataExports.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (export is null)
        {
            return Result.Failure(DataExportErrors.NotFound);
        }

        if (export.EffectiveStatus(DateTimeOffset.UtcNow) != DataExportStatus.Prepared)
        {
            return Result.Failure(DataExports.DataExport.NotStartable);
        }

        var tenantId = db.RequiredTenantId();
        var slot = runtime.Slots.Start(tenantId, id);
        if (slot != SlotOutcome.Taken)
        {
            return Result.Failure(slot == SlotOutcome.Full ? DataExportErrors.ServerBusy : DataExports.DataExport.NotStartable);
        }

        try
        {
            return await RunAsync(export, ticket, http, ct);
        }
        finally
        {
            runtime.Slots.Release(tenantId, id);
        }
    }

    private async Task<Result> RunAsync(DataExports.DataExport export, ExportTicket ticket, HttpContext http, CancellationToken ct)
    {
        // One snapshot for every table of HR (AC-51.11). The first query after this fixes the moment.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlAsync($"SET TRANSACTION READ ONLY", ct);
        // A slow reader holds a statement open while a table goes out.
        await db.Database.ExecuteSqlAsync($"SET LOCAL statement_timeout = '10min'", ct);
        await db.Database.ExecuteSqlAsync($"SET LOCAL idle_in_transaction_session_timeout = '10min'", ct);
        _ = await db.Sites.CountAsync(ct);

        // After the snapshot, so that everyone in it has an entry in the view log.
        var started = await StartAsync(ticket.TenantId, export.Id, ct);
        return started.IsFailure
            ? started
            : await FinishAsync(export, ticket, http, () => snapshot.CommitAsync(CancellationToken.None), ct);
    }

    // The entry says Running now: every way out ends it (AC-51.16, AC-51.17).
    private async Task<Result> FinishAsync(
        DataExports.DataExport export, ExportTicket ticket, HttpContext http, Func<Task> snapshotDone, CancellationToken ct)
    {
        Action<DataExports.DataExport>? outcome = null;
        try
        {
            // Waiting for the lock can take a minute, in which the access may have ended (AC-51.4).
            if (!await ExportWatch.MayStillAsync(scopes, ticket, ct))
            {
                outcome = EndedEarly(stopped: true);
                return Result.Failure(DataExportErrors.TicketInvalid);
            }

            await NotifyAsync(ticket.TenantId, export.RequestedByEmail);
            outcome = await SendAsync(export.Id, ticket, http, snapshotDone, ct);
            return Result.Success();
        }
        finally
        {
            await EndAsync(ticket.TenantId, export.Id, outcome ?? EndedEarly(ct.IsCancellationRequested));
        }
    }

    // A server that shuts down also cuts its requests off: that is its failure, not the reader's.
    private Action<DataExports.DataExport> EndedEarly(bool stopped)
    {
        if (stopped && !runtime.Stopping.IsCancellationRequested)
        {
            return export => export.Stop(DateTimeOffset.UtcNow);
        }

        return export => export.Fail(DateTimeOffset.UtcNow);
    }

    // Nothing has been sent yet: when the entries cannot be saved, the export says so and nothing leaves (AC-51.14).
    private async Task<Result> StartAsync(string tenantId, Guid exportId, CancellationToken ct)
    {
        var saved = false;
        try
        {
            var result = await new ExportStart(scopes, runtime.Limits).RunAsync(tenantId, exportId, ct);
            saved = result.IsSuccess || result.Error != DataExportErrors.ServerBusy;
            return result;
        }
        finally
        {
            if (!saved)
            {
                await EndAsync(tenantId, exportId, EndedEarly(ct.IsCancellationRequested));
            }
        }
    }

    // Without the request's token: the export has started, so the owners are told also when the reader has left.
    private async Task NotifyAsync(string tenantId, string requestedByEmail)
    {
        try
        {
            await members.NotifyOwnersAsync(tenantId, requestedByEmail, DateTimeOffset.UtcNow, CancellationToken.None);
        }
        catch (Exception exception)
        {
            // The email does not stop the export (AC-51.15).
            LogNotNotified(exception.GetType().Name);
        }
    }

    // Sends the file and says how the export ended.
    private async Task<Action<DataExports.DataExport>> SendAsync(
        Guid exportId, ExportTicket ticket, HttpContext http, Func<Task> snapshotDone, CancellationToken ct)
    {
        // Our own rule about slow readers is the only one.
        if (http.Features.Get<IHttpMinResponseDataRateFeature>() is { } rate)
        {
            rate.MinDataRate = null;
        }

        await using var client = new ClientStream(http.Response.Body, new SlowReaderRule(runtime.Limits.SlowWindow, runtime.Limits.MinimumBytes));
        await using var watch = new ExportWatch(scopes, runtime.Limits, client, ticket, ct);
        client.EndsWith = watch.Token;
        try
        {
            NoStoreAttribute.Apply(http.Response.Headers);
            http.Response.ContentType = "application/zip";
            var today = NzCalendar.Today(DateTimeOffset.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            http.Response.Headers.ContentDisposition = $"attachment; filename=coresuite-export-{today}.zip";
            var archive = new ExportArchive(db, new HrExportSource(db), sources, storage);
            var totals = await archive.WriteAsync(client, snapshotDone, watch.Token);
            await client.FlushAsync(watch.Token);
            // A write to a reader that left can seem to succeed; the request says so.
            watch.Token.ThrowIfCancellationRequested();
            var size = client.Written;
            return export => export.Complete(totals.Files, totals.Missing, size, DateTimeOffset.UtcNow);
        }
        catch (Exception exception)
        {
            // Read before the connection is cut, which itself cancels the request.
            var stopped = watch.Stopped || client.Broken || ct.IsCancellationRequested;
            http.Abort();
            LogNotSent(exportId, stopped, exception.GetType().Name);
            return EndedEarly(stopped);
        }
    }

    // In a scope of its own, without the request's token: the outcome is saved also when the request is over, and tried again
    // after a short failure of the database. If it never works, the entry reads as
    // Failed at once and the next export ends it.
    private async Task EndAsync(string tenantId, Guid exportId, Action<DataExports.DataExport> transition)
    {
        for (var attempt = 1; attempt <= runtime.Limits.EndTries; attempt++)
        {
            try
            {
                await TenantScope.RunAsync(scopes, tenantId, provider =>
                    SaveEndAsync(provider.GetRequiredService<HrDbContext>(), exportId, transition));
                return;
            }
            catch (Exception exception)
            {
                LogNotRecorded(exportId, attempt, exception.GetType().Name);
                if (attempt < runtime.Limits.EndTries)
                {
                    await Task.Delay(runtime.Limits.EndRetryDelay, CancellationToken.None);
                }
            }
        }
    }

    private static async Task SaveEndAsync(HrDbContext context, Guid exportId, Action<DataExports.DataExport> transition)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
        var export = await context.LockDataExportAsync(exportId, CancellationToken.None);
        // A commit whose answer was lost has ended it already.
        if (export is { Status: DataExportStatus.Prepared or DataExportStatus.Running })
        {
            transition(export);
            await context.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The owners were not told about a data export ({Reason}).")]
    private partial void LogNotNotified(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Data export {ExportId} ended early (stopped: {Stopped}, {Reason}).")]
    private partial void LogNotSent(Guid exportId, bool stopped, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "The end of data export {ExportId} was not saved (try {Attempt}, {Reason}).")]
    private partial void LogNotRecorded(Guid exportId, int attempt, string reason);
}
