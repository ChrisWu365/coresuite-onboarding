using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.Approve;

/// <summary>
/// "Approve and generate contract". <c>PayRate</c> replaces the invite's rate when it differs (same rules as the invite);
/// <c>StartDate</c> is needed only for a candidate from before the agreement flow that has none (today or later).
/// </summary>
public sealed record ApproveRequest(decimal? PayRate = null, DateOnly? StartDate = null);

public sealed class ApproveValidator : AbstractValidator<ApproveRequest>
{
    public ApproveValidator()
    {
        RuleFor(request => request.PayRate)
            .Custom((payRate, context) =>
            {
                if (payRate is { } rate && Candidate.CheckPayRate(rate) is { } error)
                {
                    context.AddFailure(error.Message);
                }
            });
        RuleFor(request => request.StartDate)
            .Must(startDate => startDate is null || startDate >= WorkCalendar.Today(DateTimeOffset.UtcNow))
            .WithMessage(Candidate.StartDateInPast.Message);
    }
}

public sealed class ApproveHandler(
    HrDbContext db, ICurrentUser currentUser, ICurrentMember member, AgreementGenerator generator, CandidateLinkService links)
{
    /// <summary>
    /// PendingReview to ContractReady: the agreement is generated as at the candidate's own submission, and the candidate
    /// gets a new link by email (the old one stops working). A converter failure changes nothing (502).
    /// </summary>
    public async Task<Result<ApproveResponse>> HandleAsync(Guid id, ApproveRequest? request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        var now = DateTimeOffset.UtcNow;
        Candidate candidate;
        GeneratedAgreement generated;

        // Locked for the whole decision, the conversion included: a second decision, or the candidate acting through the
        // link, waits and then meets ContractReady. The conversion is slow; an admin decision is rare enough for that.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            if (await db.LockCandidateByIdAsync(id, ct) is not { } locked)
            {
                return Result.Failure<ApproveResponse>(CandidateErrors.NotFound);
            }

            candidate = locked;
            // Not PendingReview: the entity throws and DomainExceptionHandler answers 409.
            candidate.EnsureCanApprove();
            var prepared = await PrepareAsync(candidate, request, now, ct);
            if (prepared.IsFailure)
            {
                return Result.Failure<ApproveResponse>(prepared.Error);
            }

            // The new link is returned to this member (the endpoint needs all three groups): a view of them, saved with the generation (AC-41.10).
            db.AddPersonalLinkView(currentUser, member, candidate.Id);
            var generation = await generator.GenerateAsync(transaction, candidate, actor, now, CandidateAuditActions.Approved, prepared.Value, ct);
            if (generation.IsFailure)
            {
                return Result.Failure<ApproveResponse>(generation.Error);
            }

            generated = generation.Value;
        }

        // After the commit and outside the lock: a mail failure must not undo the approval, the admin copies the link.
        var url = links.SubmissionUrl(generated.NewToken!);
        var email = await links.TrySendAsync(candidate, url, EmailTemplateKey.AgreementReady, ct)
            ? LinkEmailResult.Sent
            : LinkEmailResult.Failed;
        var detail = await db.LoadCandidateDetailAsync(id, DetailAccess.Of(member), ct);
        return Result.Success(new ApproveResponse(detail.Value, url, candidate.TokenExpiresAt, email));
    }

    /// <summary>Applies the reviewer's changes and completes what an older candidate lacks; the audit text of a pay rate change, or null.</summary>
    private async Task<Result<string?>> PrepareAsync(Candidate candidate, ApproveRequest? request, DateTimeOffset now, CancellationToken ct)
    {
        string? change = null;
        if (request?.PayRate is { } rate && rate != candidate.PayRate)
        {
            var previous = candidate.ChangePayRate(rate);
            change = previous is { } old ? PayRateChangeText.Changed(old, rate) : PayRateChangeText.Set(rate);
        }

        if (request?.StartDate is { } startDate)
        {
            if (candidate.StartDate is not null)
            {
                return Result.Failure<string?>(Candidate.StartDateAlreadySet);
            }

            candidate.ProvideStartDate(startDate, now);
        }

        if (candidate.PayRate is null)
        {
            return Result.Failure<string?>(Candidate.PayRateRequired);
        }

        if (candidate.StartDate is null)
        {
            return Result.Failure<string?>(Candidate.StartDateRequired);
        }

        // A candidate invited before versions were locked gets the most recently changed active template now.
        if (candidate.ContractTemplateVersionId is null)
        {
            var version = await db.LockCurrentVersionAsync(null, ct);
            if (version.IsFailure)
            {
                return Result.Failure<string?>(version.Error);
            }

            candidate.LockTemplateVersion(version.Value.Id);
        }

        return Result.Success(change);
    }
}
