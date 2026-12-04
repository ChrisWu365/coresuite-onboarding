using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.CreateCandidate;

public sealed record CreateCandidateRequest(string FullName, string Email, string PositionTitle, bool SendEmail = false);

public sealed class CreateCandidateValidator : AbstractValidator<CreateCandidateRequest>
{
    public CreateCandidateValidator()
    {
        RuleFor(request => request.FullName)
            .NotEmpty().WithMessage("Full name is required.")
            .MaximumLength(Candidate.NameMaxLength).WithMessage($"Full name must be at most {Candidate.NameMaxLength} characters.");
        RuleFor(request => request.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(Candidate.EmailMaxLength).WithMessage($"Email must be at most {Candidate.EmailMaxLength} characters.")
            .EmailAddress().WithMessage("Email must be a valid email address.");
        RuleFor(request => request.PositionTitle)
            .NotEmpty().WithMessage("Position title is required.")
            .MaximumLength(Candidate.PositionTitleMaxLength)
            .WithMessage($"Position title must be at most {Candidate.PositionTitleMaxLength} characters.");
    }
}

public sealed class CreateCandidateHandler(HrDbContext db, ICurrentUser currentUser, IFieldProtector protector, CandidateLinkService links)
{
    public async Task<Result<CandidateLinkResponse>> HandleAsync(CreateCandidateRequest request, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var (candidate, token) = Candidate.Create(request.FullName, request.Email, request.PositionTitle, now);

        // The email lock is held until commit: a second create with the same address waits, then finds the first
        // candidate and is refused. Checking without the lock would let both through.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await db.LockEmailAsync(candidate.Email, ct);
            if (await db.EmployeeHasEmailAsync(protector, candidate.Email, null, ct)
                || await db.OpenCandidateHasEmailAsync(protector, candidate.Email, null, ct))
            {
                return Result.Failure<CandidateLinkResponse>(CandidateErrors.DuplicateEmail);
            }

            db.Candidates.Add(candidate);
            db.AddCandidateTransition(candidate, CandidateAuditActions.Created, fromStatus: null, currentUser.RequireUserId(), now);
            await db.SaveChangesAsync(ct);
            // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
            await transaction.CommitAsync(CancellationToken.None);
        }

        // Sent only after the candidate is stored, so nobody receives a link that does not work.
        return Result.Success(await links.BuildAsync(candidate, token, request.SendEmail, ct));
    }
}
