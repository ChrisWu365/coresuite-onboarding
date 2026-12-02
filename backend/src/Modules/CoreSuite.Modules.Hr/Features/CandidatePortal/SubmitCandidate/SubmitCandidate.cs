using System.Linq.Expressions;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;

public sealed record SubmitCandidateRequest(
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship);

public sealed record CandidateSubmittedResponse(CandidateStatus Status, DateTimeOffset SubmittedAt);

public sealed class SubmitCandidateValidator : AbstractValidator<SubmitCandidateRequest>
{
    public const int MaxAgeYears = 120;

    public SubmitCandidateValidator()
    {
        RuleFor(request => request.DateOfBirth)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Date of birth is required.")
            .Must(date => date < Today()).WithMessage("Date of birth must be in the past.")
            .Must(date => date >= Today().AddYears(-MaxAgeYears)).WithMessage($"Date of birth must be within the last {MaxAgeYears} years.");
        Text(request => request.Phone, "Phone", Candidate.PhoneMaxLength);
        Text(request => request.Address, "Address", Candidate.AddressMaxLength);
        Text(request => request.EmergencyContactName, "Emergency contact name", Candidate.NameMaxLength);
        Text(request => request.EmergencyContactPhone, "Emergency contact phone", Candidate.PhoneMaxLength);
        Text(request => request.EmergencyContactRelationship, "Emergency contact relationship", Candidate.RelationshipMaxLength);
    }

    // Evaluated on every validation, not once: the validator is a singleton and outlives the day it was created on.
    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private void Text(Expression<Func<SubmitCandidateRequest, string?>> field, string label, int maxLength) =>
        RuleFor(field)
            .NotEmpty().WithMessage($"{label} is required.")
            .MaximumLength(maxLength).WithMessage($"{label} must be at most {maxLength} characters.");
}

public sealed class SubmitCandidateHandler(HrDbContext db)
{
    public async Task<Result<CandidateSubmittedResponse>> HandleAsync(string token, SubmitCandidateRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var candidate = await db.LockCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.Denial(candidate, now) is { } denial)
        {
            return Result.Failure<CandidateSubmittedResponse>(denial);
        }

        var fromStatus = candidate!.Status;
        try
        {
            candidate.Submit(
                new CandidateSubmission(
                    request.DateOfBirth,
                    request.Phone,
                    request.Address,
                    request.EmergencyContactName,
                    request.EmergencyContactPhone,
                    request.EmergencyContactRelationship),
                now);
        }
        catch (DomainException exception)
        {
            // The validator and the checks above cover every rule of Submit; this is the entity having the last word.
            return Result.Failure<CandidateSubmittedResponse>(exception.Message);
        }

        db.AddCandidateTransition(candidate, CandidateAuditActions.Submitted, fromStatus, AuditLog.CandidateActor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);

        return Result.Success(new CandidateSubmittedResponse(candidate.Status, candidate.SubmittedAt ?? now));
    }
}
