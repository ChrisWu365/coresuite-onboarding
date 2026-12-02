using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Candidates.CreateCandidate;

public sealed record CreateCandidateRequest(string FullName, string Email, string PositionTitle, bool SendEmail);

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

public sealed class CreateCandidateHandler(HrDbContext db, ICurrentUser currentUser, CandidateLinkService links)
{
    public async Task<CandidateLinkResponse> HandleAsync(CreateCandidateRequest request, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var (candidate, token) = Candidate.Create(request.FullName, request.Email, request.PositionTitle, now);
        db.Candidates.Add(candidate);
        db.AddCandidateTransition(candidate, CandidateAuditActions.Created, fromStatus: null, currentUser.UserId ?? AuditLog.SystemActor, now);
        await db.SaveChangesAsync(ct);

        // Sent only after the candidate is stored, so nobody receives a link that does not work.
        return await links.BuildAsync(candidate, token, request.SendEmail, ct);
    }
}
