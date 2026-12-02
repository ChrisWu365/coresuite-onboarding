using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.RegenerateLink;

public sealed record RegenerateLinkRequest(bool SendEmail);

/// <summary>Nothing to check: a missing flag means "do not email". Registered because every request has a validator.</summary>
public sealed class RegenerateLinkValidator : AbstractValidator<RegenerateLinkRequest>;

public sealed class RegenerateLinkHandler(HrDbContext db, ICurrentUser currentUser, CandidateLinkService links)
{
    public async Task<Result<CandidateLinkResponse>> HandleAsync(Guid id, RegenerateLinkRequest request, CancellationToken ct)
    {
        var candidate = await db.Candidates.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (candidate is null)
        {
            return Result.Failure<CandidateLinkResponse>(CandidateErrors.NotFound);
        }

        var now = DateTimeOffset.UtcNow;
        string token;
        try
        {
            token = candidate.RegenerateToken(now);
        }
        catch (DomainException exception)
        {
            // The state machine refused: the candidate cannot edit in this status, so there is no link to issue.
            return Result.Failure<CandidateLinkResponse>(exception.Message);
        }

        db.AddCandidateAction(candidate, CandidateAuditActions.LinkRegenerated, currentUser.UserId ?? AuditLog.SystemActor, now);
        await db.SaveChangesAsync(ct);

        return Result.Success(await links.BuildAsync(candidate, token, request.SendEmail, ct));
    }
}
