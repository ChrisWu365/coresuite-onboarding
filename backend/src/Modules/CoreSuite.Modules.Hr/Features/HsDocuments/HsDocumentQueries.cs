using CoreSuite.Modules.Hr.Features.Documents;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsDocuments;

internal static class HsDocumentQueries
{
    /// <summary>Every H&amp;S document, newest first.</summary>
    public static async Task<IReadOnlyList<HsDocumentResponse>> ListHsDocumentsAsync(this HrDbContext db, CancellationToken ct)
    {
        var documents = await db.HsDocuments.AsNoTracking()
            .OrderByDescending(document => document.CreatedAt).ThenByDescending(document => document.Id)
            .ToListAsync(ct);
        var files = await db.LoadDocumentResponsesAsync(documents.Select(document => document.CurrentDocumentId), ct);
        var counts = await db.CountCurrentVersionAsync(documents, ct);
        return documents.Select(document => HsDocumentResponse.From(
            document, files[document.CurrentDocumentId], counts[document.Id].Pending, counts[document.Id].Acknowledged)).ToList();
    }

    public static async Task<HsDocumentDetailResponse?> GetHsDocumentDetailAsync(this HrDbContext db, Guid id, CancellationToken ct)
    {
        var document = await db.HsDocuments.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (document is null)
        {
            return null;
        }

        var versions = await db.HsDocumentVersions.AsNoTracking()
            .Where(version => version.HsDocumentId == id)
            .OrderByDescending(version => version.Version)
            .ToListAsync(ct);
        var files = await db.LoadDocumentResponsesAsync(versions.Select(version => version.DocumentId), ct);
        var counts = (await db.CountCurrentVersionAsync([document], ct))[document.Id];
        return new HsDocumentDetailResponse(
            HsDocumentResponse.From(document, files[document.CurrentDocumentId], counts.Pending, counts.Acknowledged),
            versions.Select(version => new HsDocumentVersionResponse(version.Version, files[version.DocumentId], version.PublishedAt)).ToList());
    }

    private static async Task<Dictionary<Guid, DocumentResponse>> LoadDocumentResponsesAsync(
        this HrDbContext db, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var documentIds = ids.Distinct().ToList();
        return await db.Documents.AsNoTracking().Include(document => document.DocumentType)
            .Where(document => documentIds.Contains(document.Id))
            .ToDictionaryAsync(document => document.Id, document => DocumentResponse.From(document, document.DocumentType!), ct);
    }
}
