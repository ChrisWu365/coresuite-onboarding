using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.CorrectInvitation;

/// <summary>
/// The corrected invitation of an <c>Invited</c> candidate. A missing <c>PayRate</c> or <c>StartDate</c> leaves the stored value;
/// a start date is checked against today only when it changes. <c>PayRate</c> and a changed <c>Email</c> need <c>pay.read</c> (403).
/// </summary>
public sealed record CorrectInvitationRequest(
    string FullName,
    string Email,
    string PositionTitle,
    decimal? PayRate = null,
    DateOnly? StartDate = null);

public sealed class CorrectInvitationValidator : AbstractValidator<CorrectInvitationRequest>
{
    public CorrectInvitationValidator()
    {
        RuleFor(request => request.FullName).PreferredName();
        RuleFor(request => request.Email).CandidateEmail();
        RuleFor(request => request.PositionTitle).JobRole();
        RuleFor(request => request.PayRate).PayRateInRange();
    }
}

public sealed class CorrectInvitationHandler(
    HrDbContext db, ICurrentUser currentUser, ICurrentMember member, IFieldProtector protector, CandidateLinkService links)
{
    public async Task<Result<CorrectInvitationResponse>> HandleAsync(Guid id, CorrectInvitationRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        // Refused before the lookup, so the 403 says nothing about whether the record exists (AC-46.19).
        if (request.PayRate is not null && !member.Has(PermissionKey.PayRead))
        {
            return Result.Failure<CorrectInvitationResponse>(PermissionErrors.PermissionDenied);
        }

        Candidate? candidate;
        string? token = null;

        // Lock order: the candidate row, then the email address, as the activation (candidate) and the employee email change
        // (employee) take theirs. No writer holds an email lock while it waits for a candidate row: the invite holds it only to
        // insert a new one. So this order cannot deadlock with them.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            candidate = await db.LockCandidateByIdAsync(id, ct);
            if (candidate is null)
            {
                return Result.Failure<CorrectInvitationResponse>(CandidateErrors.NotFound);
            }

            // Not Invited: 409 before anything about the new values is judged.
            candidate.EnsureCanCorrectInvitation();
            var email = request.Email.Trim();
            // Case is not significant in an address, so a change of case alone is no new address: no check and no new link.
            var newAddress = PersonEmails.Normalize(email) != PersonEmails.Normalize(candidate.Email);
            if (newAddress && await RefuseAddressAsync(candidate, email, ct) is { } refusal)
            {
                return Result.Failure<CorrectInvitationResponse>(refusal);
            }

            var now = DateTimeOffset.UtcNow;
            IReadOnlyList<string> changed;
            try
            {
                changed = candidate.CorrectInvitation(
                    new InvitationCorrection(request.FullName, email, request.PositionTitle, request.PayRate, request.StartDate),
                    WorkCalendar.Today(now));
            }
            catch (DomainException exception)
            {
                return Result.Failure<CorrectInvitationResponse>(exception.Error);
            }

            if (changed.Count > 0)
            {
                if (newAddress)
                {
                    token = candidate.RegenerateToken(now);
                    db.AddPersonalLinkView(currentUser, member, candidate.Id);
                }

                db.AddCandidateAction(candidate, CandidateAuditActions.InvitationCorrected, actor, now, string.Join(", ", changed));
                await db.SaveChangesAsync(ct);
                // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
                await transaction.CommitAsync(CancellationToken.None);
            }
        }

        var link = token is null ? null : await links.SendNewLinkAsync(candidate, token, EmailTemplateKey.Invitation, ct);
        var detail = await db.LoadCandidateDetailAsync(id, DetailAccess.Of(member), ct);
        return Result.Success(new CorrectInvitationResponse(detail.Value, link));
    }

    /// <summary>Why the candidate may not be given this new address, or null. Takes the email lock before it looks for holders.</summary>
    private async Task<Error?> RefuseAddressAsync(Candidate candidate, string email, CancellationToken ct)
    {
        // The new link leads to the agreement, which states the pay rate (AC-46.35). Required whether or not a rate is set,
        // so the answer does not reveal which.
        if (!member.Has(PermissionKey.PayRead))
        {
            return PermissionErrors.PermissionDenied;
        }

        // The new link opens what the candidate entered, so sending it elsewhere needs all of that access (AC-46.18).
        if (!DetailAccess.Of(member).Full && await db.HasEnteredDetailsAsync(candidate, ct))
        {
            return PermissionErrors.PermissionDenied;
        }

        await db.LockEmailAsync(email, ct);
        if (await db.EmployeeHasEmailAsync(protector, email, null, ct))
        {
            return CandidateErrors.EmailEmployed;
        }

        return await db.OpenCandidateHasEmailAsync(protector, email, candidate.Id, ct) ? CandidateErrors.DuplicateEmail : null;
    }
}
