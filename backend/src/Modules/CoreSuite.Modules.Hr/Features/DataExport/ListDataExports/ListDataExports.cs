using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.DataExport.ListDataExports;

public sealed class ListDataExportsHandler(HrDbContext db, ExportSlots slots)
{
    private const int Newest = 50;

    public async Task<DataExportsResponse> HandleAsync(CancellationToken ct)
    {
        var exports = await db.DataExports.AsNoTracking()
            .OrderByDescending(export => export.RequestedAt).ThenByDescending(export => export.Id)
            .Take(Newest).ToListAsync(ct);
        var dead = await DeadAsync(exports, ct);
        var now = DateTimeOffset.UtcNow;
        return new DataExportsResponse(
        [
            .. exports.Select(export => dead.TryGetValue(export.Id, out var current) ? Shown(current, now) : export.ToResponse(now)),
        ]);
    }

    // The rows that read Running without a download here, read again: a download saves its end before it gives its place back,
    // so one that ended meanwhile reads ended now.
    private async Task<Dictionary<Guid, DataExports.DataExport>> DeadAsync(List<DataExports.DataExport> exports, CancellationToken ct)
    {
        var tenantId = db.RequiredTenantId();
        var unplaced = exports.Where(export => export.Status == DataExportStatus.Running && !slots.IsRunning(tenantId, export.Id))
            .Select(export => export.Id).ToList();
        return unplaced.Count == 0
            ? []
            : await db.DataExports.AsNoTracking().Where(export => unplaced.Contains(export.Id)).ToDictionaryAsync(export => export.Id, ct);
    }

    // Still Running on the second reading: nothing will ever end it, so it reads as failed (AC-51.17).
    private static DataExportResponse Shown(DataExports.DataExport current, DateTimeOffset now)
    {
        var response = current.ToResponse(now);
        return response.Status == DataExportStatus.Running ? response with { Status = DataExportStatus.Failed } : response;
    }
}
