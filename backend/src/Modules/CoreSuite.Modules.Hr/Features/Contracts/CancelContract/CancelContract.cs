using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Contracts.CancelContract;

public sealed class CancelContractHandler(HrDbContext db, ICurrentUser currentUser)
{
    /// <summary>Cancels a <c>ReadyToSend</c> or <c>Sent</c> contract; both PDFs stay.</summary>
    public async Task<Result<ContractResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // Locked: two cancels (or a cancel and a send) run in turn, and the second one meets the status the first left.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockContractByIdAsync(id, ct) is not { } contract)
        {
            return Result.Failure<ContractResponse>(ContractErrors.NotFound);
        }

        var now = DateTimeOffset.UtcNow;
        // A lapsed Sent contract is Expired, not cancellable: record the expiry, then refuse.
        if (await db.ExpireIfLapsedAsync(contract, transaction, actor, now, ct))
        {
            return Result.Failure<ContractResponse>(ContractErrors.Expired);
        }

        var from = contract.Status;
        try
        {
            contract.Cancel();
        }
        catch (DomainException exception)
        {
            return Result.Failure<ContractResponse>(exception.Error);
        }

        db.AddContractTransition(contract, ContractAuditActions.Cancelled, from, actor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToResponseAsync(contract, now, ct));
    }
}
