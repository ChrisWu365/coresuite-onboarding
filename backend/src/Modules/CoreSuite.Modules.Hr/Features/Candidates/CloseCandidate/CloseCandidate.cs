using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.CloseCandidate;

/// <summary>
/// How a candidate is closed. Before the agreement is signed: <c>reason</c> only. After it: <c>outcome</c> with its own fields,
/// and no <c>reason</c>. Everyone who may open the candidate can read what is sent here.
/// </summary>
/// <param name="Reason">Why the application is closed (1 to 1000 characters); only without <c>outcome</c>.</param>
/// <param name="Outcome">What happened to a candidate who has signed the agreement.</param>
/// <param name="ToldOn">For <c>Withdrew</c>: the day the candidate told HR (a New Zealand date).</param>
/// <param name="ToldBy">For <c>Withdrew</c>: how the candidate told HR.</param>
/// <param name="Condition">For <c>ConditionNotMet</c>: the condition of the offer that was not met.</param>
/// <param name="Note">With <c>outcome</c>, at most 500 characters; required for <c>EnteredInError</c> and for the condition <c>Other</c>.</param>
public sealed record CloseCandidateRequest(
    string? Reason = null,
    ClosingOutcome? Outcome = null,
    DateOnly? ToldOn = null,
    WithdrawalNotice? ToldBy = null,
    OfferCondition? Condition = null,
    string? Note = null)
{
    internal SignedClosing ToSignedClosing(ClosingOutcome outcome) => new(outcome, ToldOn, ToldBy, Condition, Note);
}

public sealed class CloseCandidateValidator : AbstractValidator<CloseCandidateRequest>
{
    public CloseCandidateValidator()
    {
        When(request => request.Outcome is null, () => RuleFor(request => request.Reason!).ReviewReason());
        RuleFor(request => request).Custom(CheckFieldsOfTheOutcome);
    }

    // Everything that is wrong with the request by itself: refused before the candidate is read (AC-49.12).
    private static void CheckFieldsOfTheOutcome(CloseCandidateRequest request, ValidationContext<CloseCandidateRequest> context)
    {
        if (request.Outcome is { } outcome)
        {
            if (request.Reason is not null)
            {
                context.AddFailure("reason", "A reason is not used with an outcome; write a note.");
            }

            foreach (var error in request.ToSignedClosing(outcome).FieldErrors(WorkCalendar.Today(DateTimeOffset.UtcNow)))
            {
                context.AddFailure(error.Field!, error.Message);
            }

            return;
        }

        (string Field, bool Given)[] fields =
        [
            ("toldOn", request.ToldOn is not null), ("toldBy", request.ToldBy is not null),
            ("condition", request.Condition is not null), ("note", request.Note is not null),
        ];
        foreach (var (field, _) in fields.Where(entry => entry.Given))
        {
            context.AddFailure(field, "This field is used only with an outcome.");
        }
    }
}

public sealed class CloseCandidateHandler(HrDbContext db, ICurrentUser currentUser, ICurrentMember member)
{
    /// <summary>
    /// To <c>Closed</c>, which is final. An unsigned agreement is cancelled with it, its PDF kept; a signed one is not touched.
    /// The completion email, if it is still unsent or failed, is cancelled.
    /// </summary>
    public async Task<Result<CandidateDetail>> HandleAsync(Guid id, CloseCandidateRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // Lock order: completion email jobs, candidate, contracts. The job before the candidate is the sender's order, so the two
        // cannot deadlock. The candidate lock is the one signing takes, so closing and signing run one after the other and the
        // second is judged by the status the first left.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var jobs = await db.LockCompletionJobsToCancelAsync(id, ct);
            if (await db.LockCandidateByIdAsync(id, ct) is not { } candidate)
            {
                return Result.Failure<CandidateDetail>(CandidateErrors.NotFound);
            }

            var now = DateTimeOffset.UtcNow;
            var fromStatus = candidate.Status;
            if (await CloseAsync(candidate, request, now, ct) is { } refusal)
            {
                return Result.Failure<CandidateDetail>(refusal);
            }

            var reason = request.Outcome is null ? request.Reason!.Trim() : ClosingHistory.Stored(candidate);
            db.AddCandidateTransition(candidate, CandidateAuditActions.Closed, fromStatus, actor, now, reason);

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

            // Once more: a signing that held the candidate may have queued a job after the first look.
            foreach (var job in jobs.Union(await db.LockQueuedCompletionJobsAsync(id, ct)))
            {
                job.Cancel(now);
            }

            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        // Read back as the detail endpoint does (history and documents included), after the lock is released.
        return await db.LoadCandidateDetailAsync(id, DetailAccess.Of(member), ct);
    }

    // Which kind of closing fits is decided by the locked candidate. An Active or Closed one fits neither: the machine answers 409.
    private async Task<Error?> CloseAsync(Candidate candidate, CloseCandidateRequest request, DateTimeOffset now, CancellationToken ct)
    {
        if (request.Outcome is not { } outcome)
        {
            if (candidate.ClosesWithOutcome)
            {
                return ClosingErrors.OutcomeRequired;
            }

            candidate.Close(request.Reason!);
            return null;
        }

        if (candidate.ClosesWithReason)
        {
            return ClosingErrors.NotSigned;
        }

        var signedAt = await db.ContractSignatures.Where(signature => signature.CandidateId == candidate.Id)
            .Select(signature => (DateTimeOffset?)signature.SignedAt).SingleOrDefaultAsync(ct);
        // Read under the candidate lock, which signing the induction takes too.
        var inducted = await db.HsInductions.AnyAsync(induction => induction.CandidateId == candidate.Id, ct);
        try
        {
            candidate.CloseSigned(
                request.ToSignedClosing(outcome), signedAt is { } signed ? WorkCalendar.Today(signed) : null, inducted,
                WorkCalendar.Today(now));
            return null;
        }
        catch (DomainException exception) when (exception.Error.Kind == ErrorKind.Validation)
        {
            return exception.Error;
        }
    }
}
