using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Storage;

namespace CoreSuite.Modules.Hr.Features.DataExport.PrepareDataExport;

/// <summary>Confirms an export of the company's data.</summary>
/// <param name="Code">The current 6-digit code of your authenticator app; blanks are ignored. A recovery code does not count.</param>
public sealed record CreateDataExportRequest(string Code);

public sealed class CreateDataExportValidator : AbstractValidator<CreateDataExportRequest>
{
    public CreateDataExportValidator() =>
        RuleFor(request => request.Code).Must(IsCode).WithMessage("Enter the 6-digit code of your authenticator app.");

    private static bool IsCode(string? code)
    {
        var digits = string.Concat((code ?? string.Empty).Where(character => !char.IsWhiteSpace(character)));
        return digits.Length == 6 && digits.All(char.IsAsciiDigit);
    }
}

public sealed class PrepareDataExportHandler(
    HrDbContext db, ICurrentUser user, IDataExportMembers members, ExportSlots slots, ExportTickets tickets)
{
    public async Task<Result<DataExportResponse>> HandleAsync(CreateDataExportRequest request, HttpResponse response, CancellationToken ct)
    {
        var tenantId = db.RequiredTenantId();
        var userId = Guid.Parse(user.RequireUserId());
        var export = DataExports.DataExport.Create(userId, user.RequireEmail(), DateTimeOffset.UtcNow);

        // The place before the code: a busy server does not use the code up.
        var reservation = slots.Reserve(tenantId, export.Id);
        if (reservation.Outcome != SlotOutcome.Taken)
        {
            return Result.Failure<DataExportResponse>(
                reservation.Outcome == SlotOutcome.CompanyRunning ? DataExportErrors.ExportRunning : DataExportErrors.ServerBusy);
        }

        var recorded = false;
        try
        {
            var code = string.Concat(request.Code.Where(character => !char.IsWhiteSpace(character)));
            var confirmation = await members.ConfirmAsync(userId, code, ct);
            if (confirmation.Result != ExportCodeResult.Confirmed)
            {
                return Result.Failure<DataExportResponse>(
                    confirmation.Result == ExportCodeResult.Locked ? DataExportErrors.AccountLocked : DataExportErrors.CodeInvalid);
            }

            var refused = await RecordAsync(tenantId, export, ct);
            if (refused is not null)
            {
                return Result.Failure<DataExportResponse>(refused);
            }

            recorded = true;
            if (!slots.Confirm(tenantId, export.Id))
            {
                // Recorded, but without a cookie nobody can download it: it ends now. No row lock: only the request that took the
                // place can touch this row, and it would set the same state.
                export.Expire(DateTimeOffset.UtcNow);
                await db.SaveChangesAsync(CancellationToken.None);
                return Result.Failure<DataExportResponse>(DataExportErrors.ExportRunning);
            }

            tickets.Issue(response, new ExportTicket(userId, tenantId, export.Id, confirmation.SecurityStamp));
            return Result.Success(export.ToResponse(export.RequestedAt));
        }
        finally
        {
            if (!recorded)
            {
                slots.Undo(tenantId, export.Id);
            }
        }
    }

    // A confirmed export that has not started is over once a new one is asked for (AC-51.18). Refused
    // when another request of the company has taken the place meanwhile: only the one that holds it can be downloaded.
    // The error, with nothing changed, or null when recorded.
    private async Task<Error?> RecordAsync(string tenantId, DataExports.DataExport export, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The company before any other lock: its deletion waits, or has happened and no row may be written (slice 60).
        if (!await members.LockCompanyAsync(tenantId, transaction.GetDbTransaction(), ct))
        {
            return DataExportErrors.NotFound;
        }

        var open = await db.LockOpenDataExportsAsync(ct);
        if (!slots.Holds(tenantId, export.Id))
        {
            return DataExportErrors.ExportRunning;
        }

        foreach (var earlier in open)
        {
            if (earlier.Status == DataExportStatus.Prepared)
            {
                earlier.Expire(export.RequestedAt);
            }
            else
            {
                // The place is ours, so no download of the company runs here: its end was never saved (AC-51.17).
                earlier.Fail(export.RequestedAt);
            }
        }

        db.DataExports.Add(export);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(CancellationToken.None);
        return null;
    }
}
