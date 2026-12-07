namespace CoreSuite.Modules.Hr.Features.ContractTemplates.ListContractTemplates;

public sealed class ListContractTemplatesHandler(HrDbContext db)
{
    /// <summary>Every contract template, the one changed last first; an empty list when there are none.</summary>
    public async Task<IReadOnlyList<ContractTemplateResponse>> HandleAsync(CancellationToken ct) => await db.ListContractTemplatesAsync(ct);
}
