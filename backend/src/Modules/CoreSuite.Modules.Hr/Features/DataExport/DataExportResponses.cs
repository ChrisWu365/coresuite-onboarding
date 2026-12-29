using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>One export of the company's data.</summary>
/// <param name="Id">The export; also names the file to download.</param>
/// <param name="RequestedByEmail">The email of the member who asked for it, as it was then.</param>
/// <param name="RequestedAt">When it was asked for (UTC).</param>
/// <param name="Status">
/// <c>Prepared</c>: confirmed, the download has not started. <c>NotStarted</c>: it never started (5 minutes passed, or a newer
/// export replaced it). <c>Running</c>: being downloaded. <c>Completed</c>: the server sent everything. <c>Stopped</c>: the
/// download was cancelled, lost or too slow, or the access ended. <c>Failed</c>: the server failed.
/// </param>
/// <param name="EndedAt">When it ended (UTC); <c>null</c> while it has not, and for one that was never started and not replaced.</param>
/// <param name="FileCount">Files in the export; set when <c>Completed</c>.</param>
/// <param name="MissingFileCount">Files that could not be read; set when <c>Completed</c>.</param>
/// <param name="SizeBytes">Size of the ZIP file; set when <c>Completed</c>.</param>
public sealed record DataExportResponse(
    Guid Id,
    string RequestedByEmail,
    DateTimeOffset RequestedAt,
    DataExportStatus Status,
    DateTimeOffset? EndedAt,
    int? FileCount,
    int? MissingFileCount,
    long? SizeBytes);

/// <summary>The exports of the company.</summary>
/// <param name="Exports">The newest 50, newest first.</param>
public sealed record DataExportsResponse(IReadOnlyList<DataExportResponse> Exports);

internal static class DataExportMapping
{
    public static DataExportResponse ToResponse(this DataExports.DataExport export, DateTimeOffset now) => new(
        export.Id, export.RequestedByEmail, export.RequestedAt, export.EffectiveStatus(now), export.EndedAt, export.FileCount,
        export.MissingFileCount, export.SizeBytes);
}

/// <summary>Expected failures of the data export.</summary>
public static class DataExportErrors
{
    public static readonly Error CodeInvalid = new(
        ErrorKind.Validation, "code_invalid", "The code is wrong or was already used. Wait for the next code and try again.", "code");

    public static readonly Error ExportRunning = new(ErrorKind.Conflict, "export_running", "An export of this company is running.");

    public static readonly Error AccountLocked = new(
        ErrorKind.Conflict, "account_locked", "Too many wrong codes: your account is locked for 5 minutes.");

    public static readonly Error ServerBusy = new(ErrorKind.ServiceUnavailable, "server_busy", "The server is busy. Try again later.");

    public static readonly Error NotFound = new(ErrorKind.NotFound, "export_not_found", "The export was not found.");

    public static readonly Error TicketInvalid = new(
        ErrorKind.Forbidden, "ticket_invalid", "This download is not allowed. Ask for a new export.");
}
