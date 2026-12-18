using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.CreateCandidate;

/// <summary>
/// The recruiter's invite. <c>FullName</c> is the candidate's preferred name (the candidate enters the legal names
/// in the wizard) and <c>PositionTitle</c> the job role; <c>PayRate</c> is NZD per hour and <c>StartDate</c> the first
/// working day (today or later, New Zealand date). <c>RequireReviewBeforeContract</c> sends the details to HR before the
/// agreement is generated. <c>ContractTemplateId</c> picks the agreement template; empty means the most recently changed
/// active one. The template's current version is locked to the candidate. <c>PayRate</c> must not be sent without
/// <c>pay.read</c> (403 <c>permission_denied</c>); with it, a missing pay rate is a 400 under <c>payRate</c>.
/// </summary>
public sealed record CreateCandidateRequest(
    string FullName,
    string Email,
    string PositionTitle,
    decimal? PayRate,
    [property: JsonRequired] DateOnly StartDate,
    string? MobilePhone = null,
    bool SendEmail = false,
    bool RequireReviewBeforeContract = false,
    Guid? ContractTemplateId = null);

public sealed class CreateCandidateValidator : AbstractValidator<CreateCandidateRequest>
{
    public CreateCandidateValidator()
    {
        RuleFor(request => request.FullName)
            .NotEmpty().WithMessage("Preferred name is required.")
            .MaximumLength(Candidate.PreferredNameMaxLength).WithMessage($"Preferred name must be at most {Candidate.PreferredNameMaxLength} characters.");
        RuleFor(request => request.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(Candidate.EmailMaxLength).WithMessage($"Email must be at most {Candidate.EmailMaxLength} characters.")
            .EmailAddress().WithMessage("Email must be a valid email address.");
        RuleFor(request => request.PositionTitle)
            .NotEmpty().WithMessage("Job role is required.")
            .MaximumLength(Candidate.PositionTitleMaxLength)
            .WithMessage($"Job role must be at most {Candidate.PositionTitleMaxLength} characters.");
        RuleFor(request => request.PayRate)
            .Custom((payRate, context) =>
            {
                // Whether a pay rate is required depends on the caller (pay.read), so the handler decides that; only the range is checked here.
                if (payRate is { } rate && Candidate.CheckPayRate(rate) is { } error)
                {
                    context.AddFailure(error.Message);
                }
            });
        RuleFor(request => request.StartDate)
            .Must(startDate => startDate >= WorkCalendar.Today(DateTimeOffset.UtcNow)).WithMessage(Candidate.StartDateInPast.Message);
        RuleFor(request => request.MobilePhone)
            .MaximumLength(Candidate.PhoneMaxLength).WithMessage($"Mobile phone must be at most {Candidate.PhoneMaxLength} characters.");
    }
}

public sealed class CreateCandidateHandler(
    HrDbContext db, ICurrentUser currentUser, ICurrentMember member, IFieldProtector protector, CandidateLinkService links)
{
    public async Task<Result<CandidateLinkResponse>> HandleAsync(CreateCandidateRequest request, CancellationToken ct)
    {
        // A pay rate from a member who may not read pay is refused, not ignored; with pay.read it is required. Without pay.read the
        // candidate is created with none and goes to review on submit (Candidate.NeedsReview), where someone with pay.read sets it (AC-31.20).
        var mayReadPay = member.Has(PermissionKey.PayRead);
        if (!mayReadPay && request.PayRate is not null)
        {
            return Result.Failure<CandidateLinkResponse>(PermissionErrors.PermissionDenied);
        }

        if (mayReadPay && request.PayRate is null)
        {
            return Result.Failure<CandidateLinkResponse>(Candidate.PayRateRequired);
        }

        var now = DateTimeOffset.UtcNow;
        Candidate candidate;
        string token;

        // The email lock is held until commit: a second create with the same address waits, then finds the first
        // candidate and is refused. Checking without the lock would let both through.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var email = request.Email.Trim();
            await db.LockEmailAsync(email, ct);
            // A person who left (Inactive) may be invited again; one still employed must be offboarded first.
            if (await db.EmployeeHasEmailAsync(protector, email, null, ct))
            {
                return Result.Failure<CandidateLinkResponse>(CandidateErrors.EmailEmployed);
            }

            if (await db.OpenCandidateHasEmailAsync(protector, email, null, ct))
            {
                return Result.Failure<CandidateLinkResponse>(CandidateErrors.DuplicateEmail);
            }

            // Share-locked after the email lock (never the other way round): a deactivation or a new version of the
            // template waits until this candidate is stored with the version read here.
            var version = await db.LockCurrentVersionAsync(request.ContractTemplateId, ct);
            if (version.IsFailure)
            {
                return Result.Failure<CandidateLinkResponse>(version.Error);
            }

            (candidate, token) = Candidate.Create(
                request.FullName, request.Email, request.PositionTitle, now, request.PayRate, request.MobilePhone,
                request.StartDate, request.RequireReviewBeforeContract, version.Value.Id);

            db.Candidates.Add(candidate);
            db.CandidateHsVersions.AddRange(
                (await CurrentMandatoryHsVersionIdsAsync(ct)).Select(versionId => new CandidateHsVersion(candidate.Id, versionId)));
            db.AddCandidateTransition(candidate, CandidateAuditActions.Created, fromStatus: null, currentUser.RequireUserId(), now);
            // The link is returned to this member when they hold all three groups: that is a view of them (AC-41.10), saved with the link.
            db.AddPersonalLinkView(currentUser, member, candidate.Id);
            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        // Sent only after the candidate is stored, so nobody receives a link that does not work.
        return Result.Success(await links.BuildAsync(candidate, token, request.SendEmail, ct));
    }

    /// <summary>
    /// The current version of every active mandatory H&amp;S document, as the set the candidate is locked to (may be empty).
    /// Read without a lock on purpose (the contract template is share-locked, this is not): any version that was current while
    /// the invite ran is a valid "current at invite time" snapshot (PRD section 7, decision 5), and a publish racing the invite
    /// cannot corrupt anything: the candidate is locked to whichever version it saw.
    /// </summary>
    private async Task<List<Guid>> CurrentMandatoryHsVersionIdsAsync(CancellationToken ct) =>
        await (from document in db.HsDocuments.AsNoTracking()
               where document.IsActive && document.IsMandatory
               join version in db.HsDocumentVersions.AsNoTracking()
                   on new { HsDocumentId = document.Id, Version = document.CurrentVersion } equals new { version.HsDocumentId, version.Version }
               select version.Id).ToListAsync(ct);
}
