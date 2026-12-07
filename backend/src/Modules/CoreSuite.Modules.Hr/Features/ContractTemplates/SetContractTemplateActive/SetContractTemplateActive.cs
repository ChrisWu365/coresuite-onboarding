using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates.SetContractTemplateActive;

/// <param name="IsActive">Required in the payload: a body without it must be rejected, not read as "deactivate".</param>
public sealed record SetContractTemplateActiveRequest([property: JsonRequired] bool IsActive);

public sealed class SetContractTemplateActiveHandler(HrDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<ContractTemplateResponse>> HandleAsync(Guid id, SetContractTemplateActiveRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockContractTemplateByIdAsync(id, ct) is not { } template)
        {
            return Result.Failure<ContractTemplateResponse>(ContractTemplateErrors.NotFound);
        }

        // Setting the flag to its current value is allowed, changes nothing and writes no audit row.
        if (template.IsActive != request.IsActive)
        {
            if (request.IsActive)
            {
                template.Reactivate();
            }
            else
            {
                template.Deactivate();
            }

            db.AddContractTemplateAction(
                template.Id,
                request.IsActive ? ContractTemplateAuditActions.Reactivated : ContractTemplateAuditActions.Deactivated,
                actor,
                DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(ct);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);

        var publishedAt = await db.ContractTemplateVersions.AsNoTracking()
            .Where(version => version.ContractTemplateId == template.Id && version.Version == template.CurrentVersion)
            .Select(version => version.PublishedAt).SingleAsync(ct);
        return Result.Success(ContractTemplateResponse.From(template, publishedAt));
    }
}
