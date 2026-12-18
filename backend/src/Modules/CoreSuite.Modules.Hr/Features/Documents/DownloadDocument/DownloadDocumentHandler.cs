using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;

/// <summary>The decrypted content of a document with what the browser needs to save it.</summary>
public sealed record DocumentContent(Stream Content, string ContentType, string FileName);

public sealed class DownloadDocumentHandler(HrDbContext db, IFileStorageService storage, ICurrentMember member, ICurrentUser user)
{
    /// <summary>
    /// The permission depends on the file, so the endpoint is open to every member and this decides, before storage is read. An unknown id is
    /// 404 only for a caller who may read every kind of file; for anyone else it is 403, so nobody can test whether a file exists.
    /// A file of a candidate or employee is logged once its content is read and before it is returned, so a file whose entry cannot be saved is
    /// not returned (AC-41.9, AC-41.11); a contract template or H&amp;S document that belongs to nobody is not logged.
    /// </summary>
    public async Task<Result<DocumentContent>> HandleAsync(Guid id, CancellationToken ct)
    {
        var file = await db.Documents.AsNoTracking()
            .Where(row => row.Id == id)
            .Select(row => new { row.DocumentTypeId, row.CandidateId, row.EmployeeId })
            .SingleOrDefaultAsync(ct);
        if (file is null)
        {
            return Result.Failure<DocumentContent>(DocumentAccess.MayLearnItIsMissing(member) ? DocumentErrors.NotFound : PermissionErrors.PermissionDenied);
        }

        var hasOwner = file.CandidateId is not null || file.EmployeeId is not null;
        if (!DocumentAccess.Needs(file.DocumentTypeId, hasOwner).All(member.Has))
        {
            return Result.Failure<DocumentContent>(PermissionErrors.PermissionDenied);
        }

        var content = await db.ReadDocumentAsync(storage, id, ct);
        if (content.IsFailure || !hasOwner)
        {
            return content;
        }

        try
        {
            await db.AddFileViewAsync(user, file.DocumentTypeId, file.CandidateId, file.EmployeeId, ct);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            // No entry, no file: the opened stream is closed before the failure goes on to the error handler.
            await content.Value.Content.DisposeAsync();
            throw;
        }

        return content;
    }
}
