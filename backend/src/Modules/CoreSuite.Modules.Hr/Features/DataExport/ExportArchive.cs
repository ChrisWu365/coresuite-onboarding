using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <param name="Files">Files in the ZIP.</param>
/// <param name="Missing">Files that could not be read.</param>
internal sealed record ExportTotals(int Files, int Missing);

/// <summary>Writes the ZIP: README, the tables as JSON, then as CSV, the files, the manifest.</summary>
internal sealed class ExportArchive(HrDbContext db, HrExportSource hr, IEnumerable<ITenantExportSource> others, IFileStorageService storage)
{
    private const string Replaced = "The file was replaced while the export ran.";
    private const string Unreadable = "The file could not be read.";

    // snapshotDone ends the transaction the HR tables are read in; files are read without one.
    public async Task<ExportTotals> WriteAsync(Stream output, Func<Task> snapshotDone, CancellationToken ct)
    {
        var tenantId = db.RequiredTenantId();
        var files = await hr.FilesAsync(ct);
        var tables = hr.Tables(files).ToList();
        foreach (var source in others)
        {
            tables.AddRange(await source.TablesAsync(tenantId, ct));
        }

        // Not disposed after a failure: disposing writes the directory that would make the part sent so far open as a whole ZIP
        // (AC-51.16). The archive holds nothing but streams of this request.
        var archive = await ZipArchive.CreateAsync(output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, ct);
        var zip = new ExportZip(archive);
        await zip.TextAsync("README.txt", ExportReadme.Text([.. tables.Select(table => table.Spec)], others.SelectMany(source => source.LeftOut)), ct);
        var data = new List<object>();
        foreach (var table in tables)
        {
            data.Add(Listed($"data/json/{table.Spec.Name}.json", table, await zip.JsonAsync(table, ct)));
        }

        foreach (var table in tables)
        {
            data.Add(Listed($"data/csv/{table.Spec.Name}.csv", table, await zip.CsvAsync(table, ct)));
        }

        await snapshotDone();

        var (written, missing) = await FilesAsync(zip, files, ct);
        var manifest = new { companyId = tenantId, createdAt = DateTimeOffset.UtcNow, data, files = written, missing };
        await zip.TextAsync("manifest.json", JsonSerializer.Serialize(manifest, JsonSerializerOptions.Web), ct);
        await archive.DisposeAsync();
        return new ExportTotals(written.Count, missing.Count);
    }

    private static object Listed(string file, ExportTable table, int rows) => new { file, columns = table.Spec.Header, rows };

    private async Task<(List<object> Written, List<object> Missing)> FilesAsync(ExportZip zip, IReadOnlyList<ExportFile> files, CancellationToken ct)
    {
        var written = new List<object>();
        var unread = new List<ExportFile>();
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            Stream content;
            try
            {
                content = await storage.GetStreamAsync(file.StorageKey, ct);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
            {
                // The export goes on without it (AC-51.12).
                unread.Add(file);
                continue;
            }

            await using (content)
            {
                var size = content.Length;
                written.Add(new { path = file.Path, size, sha256 = await zip.FileAsync(file.Path, content, ct) });
            }
        }

        return (written, await MissingAsync(unread, ct));
    }

    // One query for all of them, after the files: a file that was replaced stays replaced.
    private async Task<List<object>> MissingAsync(List<ExportFile> unread, CancellationToken ct)
    {
        if (unread.Count == 0)
        {
            return [];
        }

        var ids = unread.Select(file => file.DocumentId).ToList();
        var now = await db.Documents.AsNoTracking().Where(row => ids.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.StorageKey, ct);
        return
        [
            .. unread.Select(file => (object)new
            {
                path = file.Path,
                documentId = file.DocumentId,
                reason = now.GetValueOrDefault(file.DocumentId) == file.StorageKey ? Unreadable : Replaced,
            }),
        ];
    }
}
