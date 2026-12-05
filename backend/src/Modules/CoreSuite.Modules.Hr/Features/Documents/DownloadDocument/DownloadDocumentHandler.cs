using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;

/// <summary>The decrypted content of a document with what the browser needs to save it.</summary>
public sealed record DocumentContent(Stream Content, string ContentType, string FileName);

public sealed class DownloadDocumentHandler(HrDbContext db, IFileStorageService storage)
{
    public Task<Result<DocumentContent>> HandleAsync(Guid id, CancellationToken ct) => db.ReadDocumentAsync(storage, id, ct);
}
