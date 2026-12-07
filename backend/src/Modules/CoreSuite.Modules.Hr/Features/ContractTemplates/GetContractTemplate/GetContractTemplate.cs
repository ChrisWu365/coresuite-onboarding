using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates.GetContractTemplate;

public sealed class GetContractTemplateHandler(HrDbContext db)
{
    public async Task<Result<ContractTemplateDetailResponse>> HandleAsync(Guid id, CancellationToken ct) =>
        await db.GetContractTemplateDetailAsync(id, ct) is { } detail
            ? Result.Success(detail)
            : Result.Failure<ContractTemplateDetailResponse>(ContractTemplateErrors.NotFound);
}
