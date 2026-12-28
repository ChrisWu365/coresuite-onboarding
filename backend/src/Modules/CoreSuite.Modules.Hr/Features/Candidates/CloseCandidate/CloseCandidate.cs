using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.CloseCandidate;

/// <summary>Why the application is closed (1 to 1000 characters). Everyone who may open the candidate can read it.</summary>
public sealed record CloseCandidateRequest(string Reason);

public sealed class CloseCandidateValidator : AbstractValidator<CloseCandidateRequest>
{
    public CloseCandidateValidator() => RuleFor(request => request.Reason).ReviewReason();
}

public sealed class CloseCandidateHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member)
{
    /// <summary>To <c>Closed</c>, which is final; an unsigned agreement is cancelled with it, its PDF kept.</summary>
    public async Task<Result<CandidateDetail>> HandleAsync(Guid id, CloseCandidateRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // Lock order candidate then contract, as the activation. The candidate lock is the one signing takes, so closing and
        // signing run one after the other and the second is judged by the status the first left.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            if (await db.LockCandidateByIdAsync(id, ct) is not { } candidate)
            {
                return Result.Failure<CandidateDetail>(CandidateErrors.NotFound);
            }

            var now = DateTimeOffset.UtcNow;
            var fromStatus = candidate.Status;
            candidate.Close(request.Reason);
            db.AddCandidateTransition(candidate, CandidateAuditActions.Closed, fromStatus, actor, now, request.Reason.Trim());

            foreach (var contract in await db.LockUnassignedContractsOfCandidateAsync(candidate.Id, ct))
            {
                // Unsigned: a generated agreement is already Sent; a lapsed or cancelled one is over.
                if (contract.Status is ContractStatus.ReadyToSend or ContractStatus.Sent)
                {
                    var contractFrom = contract.Status;
                    contract.Cancel();
                    // One microsecond later, so the history orders the two rows of this transaction.
                    db.AddContractTransition(contract, ContractAuditActions.Cancelled, contractFrom, actor, now.AddMicroseconds(1));
                }
            }

            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        // Read back as the detail endpoint does (history and documents included), after the lock is released.
        return await db.LoadCandidateDetailAsync(id, DetailAccess.Of(member), ct);
    }
}
