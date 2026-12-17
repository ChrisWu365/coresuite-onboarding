using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;

/// <summary>The decrypted content of a document with what the browser needs to save it.</summary>
public sealed record DocumentContent(Stream Content, string ContentType, string FileName);

public sealed class DownloadDocumentHandler(HrDbContext db, IFileStorageService storage, ICurrentMember member)
{
    /// <summary>
    /// The permission depends on the file, so the endpoint is open to every member and this decides, before storage is read. An unknown id is
    /// 404 only for a caller who may read every kind of file; for anyone else it is 403, so nobody can test whether a file exists.
    /// </summary>
    public async Task<Result<DocumentContent>> HandleAsync(Guid id, CancellationToken ct)
    {
        var file = await db.Documents.AsNoTracking()
            .Where(row => row.Id == id)
            .Select(row => new { row.DocumentTypeId, HasOwner = row.CandidateId != null || row.EmployeeId != null })
            .SingleOrDefaultAsync(ct);
        if (file is null)
        {
            return Result.Failure<DocumentContent>(DocumentAccess.MayLearnItIsMissing(member) ? DocumentErrors.NotFound : PermissionErrors.PermissionDenied);
        }

        return DocumentAccess.Needs(file.DocumentTypeId, file.HasOwner).All(member.Has)
            ? await db.ReadDocumentAsync(storage, id, ct)
            : Result.Failure<DocumentContent>(PermissionErrors.PermissionDenied);
    }
}
