using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.SetHsDocumentActive;

/// <param name="IsActive">Required in the payload: a body without it must be rejected, not read as "deactivate".</param>
public sealed record SetHsDocumentActiveRequest([property: JsonRequired] bool IsActive);

public sealed class SetHsDocumentActiveHandler(HrDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<HsDocumentResponse>> HandleAsync(Guid id, SetHsDocumentActiveRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockHsDocumentByIdAsync(id, ct) is not { } document)
        {
            return Result.Failure<HsDocumentResponse>(HsDocumentErrors.NotFound);
        }

        // Setting the flag to its current value is allowed, changes nothing and writes no audit row.
        if (document.IsActive != request.IsActive)
        {
            if (request.IsActive)
            {
                document.Reactivate();
            }
            else
            {
                document.Deactivate();
            }

            db.AddHsDocumentAction(
                document.Id,
                request.IsActive ? HsDocumentAuditActions.Reactivated : HsDocumentAuditActions.Deactivated,
                actor,
                DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(ct);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);

        var file = await db.Documents.AsNoTracking().Include(row => row.DocumentType)
            .SingleAsync(row => row.Id == document.CurrentDocumentId, ct);
        var counts = (await db.CountCurrentVersionAsync([document], ct))[document.Id];
        return Result.Success(HsDocumentResponse.From(
            document, DocumentResponse.From(file, file.DocumentType!), counts.Pending, counts.Acknowledged));
    }
}
