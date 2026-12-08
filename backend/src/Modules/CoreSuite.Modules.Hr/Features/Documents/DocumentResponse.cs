using CoreSuite.SharedKernel;
using CoreSuite.Modules.Hr.Documents;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>Metadata of a stored file. The content is served only by the admin download endpoint.</summary>
public sealed record DocumentResponse(
    Guid Id,
    short DocumentTypeId,
    string DocumentTypeCode,
    string OriginalFileName,
    long SizeBytes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    internal static DocumentResponse From(Document document, DocumentType type) => new(
        document.Id, type.Id, type.Code, document.OriginalFileName, document.SizeBytes, document.CreatedAt, document.UpdatedAt);
}

internal static class DocumentErrors
{
    public static readonly Error NotFound = new(ErrorKind.NotFound, "document_not_found", "Document not found.");
}

internal static class DocumentQueries
{
    /// <summary>The documents of one candidate, in the fixed order of the document types.</summary>
    public static async Task<IReadOnlyList<DocumentResponse>> ListCandidateDocumentsAsync(this HrDbContext db, Guid candidateId, CancellationToken ct) =>
        await db.Documents.AsNoTracking()
            .Where(document => document.CandidateId == candidateId)
            .OrderBy(document => document.DocumentTypeId)
            .Select(document => new DocumentResponse(
                document.Id,
                document.DocumentTypeId,
                document.DocumentType!.Code,
                document.OriginalFileName,
                document.SizeBytes,
                document.CreatedAt,
                document.UpdatedAt))
            .ToListAsync(ct);

    /// <summary>The documents of one employee, handed over at activation or uploaded later, in the order of the types, then oldest first.</summary>
    public static async Task<IReadOnlyList<DocumentResponse>> ListEmployeeDocumentsAsync(this HrDbContext db, Guid employeeId, CancellationToken ct) =>
        await db.Documents.AsNoTracking()
            .Where(document => document.EmployeeId == employeeId)
            .OrderBy(document => document.DocumentTypeId)
            .ThenBy(document => document.CreatedAt)
            .ThenBy(document => document.Id)
            .Select(document => new DocumentResponse(
                document.Id,
                document.DocumentTypeId,
                document.DocumentType!.Code,
                document.OriginalFileName,
                document.SizeBytes,
                document.CreatedAt,
                document.UpdatedAt))
            .ToListAsync(ct);
}
