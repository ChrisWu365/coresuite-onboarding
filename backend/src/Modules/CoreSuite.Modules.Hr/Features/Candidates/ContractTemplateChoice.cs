using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates;

/// <summary>Which contract template version a candidate is locked to; shared by the invite and the approval of an older candidate.</summary>
internal static class ContractTemplateChoice
{
    /// <summary>
    /// The chosen template, or the most recently changed active one, with its current version. The template row is
    /// share-locked until the caller's transaction ends and checked active after the lock, so a deactivation or a new
    /// version waits, and the version read here is the one the candidate is stored with. Call inside a transaction.
    /// </summary>
    public static async Task<Result<ContractTemplateVersion>> LockCurrentVersionAsync(
        this HrDbContext db, Guid? requestedId, CancellationToken ct)
    {
        var id = requestedId ?? await db.ContractTemplates.AsNoTracking()
            .Where(row => row.IsActive)
            .OrderByDescending(row => row.UpdatedAt).ThenByDescending(row => row.Id)
            .Select(row => (Guid?)row.Id)
            .FirstOrDefaultAsync(ct);
        if (id is null)
        {
            return Result.Failure<ContractTemplateVersion>(AgreementErrors.NoActiveTemplate);
        }

        var template = await db.LockContractTemplateForUseAsync(id.Value, ct);
        if (template is null)
        {
            return Result.Failure<ContractTemplateVersion>(requestedId is null ? AgreementErrors.NoActiveTemplate : AgreementErrors.TemplateUnknown);
        }

        if (!template.IsActive)
        {
            return Result.Failure<ContractTemplateVersion>(requestedId is null ? AgreementErrors.NoActiveTemplate : AgreementErrors.TemplateInactive);
        }

        return Result.Success(await db.ContractTemplateVersions.AsNoTracking().SingleAsync(
            row => row.ContractTemplateId == template.Id && row.Version == template.CurrentVersion, ct));
    }
}
