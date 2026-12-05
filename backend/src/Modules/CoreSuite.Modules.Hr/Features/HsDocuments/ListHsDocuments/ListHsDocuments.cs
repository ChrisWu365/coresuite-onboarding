namespace CoreSuite.Modules.Hr.Features.HsDocuments.ListHsDocuments;

public sealed class ListHsDocumentsHandler(HrDbContext db)
{
    /// <summary>Every H&amp;S document, newest first; an empty list when there are none.</summary>
    public async Task<IReadOnlyList<HsDocumentResponse>> HandleAsync(CancellationToken ct) => await db.ListHsDocumentsAsync(ct);
}
