using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.GetHsDocument;

public sealed class GetHsDocumentHandler(HrDbContext db)
{
    public async Task<Result<HsDocumentDetailResponse>> HandleAsync(Guid id, CancellationToken ct) =>
        await db.GetHsDocumentDetailAsync(id, ct) is { } detail
            ? Result.Success(detail)
            : Result.Failure<HsDocumentDetailResponse>(HsDocumentErrors.NotFound);
}
