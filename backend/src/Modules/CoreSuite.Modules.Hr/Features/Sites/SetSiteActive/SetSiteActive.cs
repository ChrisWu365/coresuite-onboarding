using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Sites.SetSiteActive;

/// <param name="IsActive">Required in the payload: a body without it must be rejected, not read as "deactivate".</param>
/// <param name="EndActiveAssignments">
/// Confirms that deactivating also ends the site's active assignments. Optional: absent means false, the safe answer.
/// </param>
/// <param name="ExpectedAssignmentCount">
/// The number of assignments the caller was shown. When <c>EndActiveAssignments</c> is true and the number that would end differs,
/// the answer is <c>409</c> with <c>activeAssignmentCount</c> and nothing changes. Optional: absent means no check. Not negative.
/// </param>
public sealed record SetSiteActiveRequest(
    [property: JsonRequired] bool IsActive, bool EndActiveAssignments = false, int? ExpectedAssignmentCount = null);

public sealed class SetSiteActiveValidator : AbstractValidator<SetSiteActiveRequest>
{
    public SetSiteActiveValidator() => RuleFor(request => request.ExpectedAssignmentCount).GreaterThanOrEqualTo(0);
}

public sealed class SetSiteActiveHandler(HrDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<SiteResponse>> HandleAsync(Guid id, SetSiteActiveRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // The site row is locked until commit: an assignment made at the same moment either commits first (and is
        // counted or ended below) or waits and is then refused because the site is inactive.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var site = await db.LockSiteForChangeAsync(id, ct);
        if (site is null)
        {
            return Result.Failure<SiteResponse>(SiteErrors.NotFound);
        }

        // Setting the flag to its current value is allowed and changes nothing.
        if (request.IsActive)
        {
            site.Activate();
        }
        else
        {
            // A row whose scheduled end has passed is already over: it is closed quietly (no audit row) and neither counted
            // for the confirmation nor "ended" again.
            var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
            var assignments = (await db.LockActiveAssignmentsAsync(site.Id, ct)).Where(row => !row.CloseIfLapsed(today)).ToList();
            // AC-47.26: the confirmation named a number. If it no longer holds, nothing is ended and the caller is asked again.
            var changedSinceShown = request.EndActiveAssignments
                && request.ExpectedAssignmentCount is { } expected && expected != assignments.Count;
            if (changedSinceShown || (assignments.Count > 0 && !request.EndActiveAssignments))
            {
                return Result.Failure<SiteResponse>(SiteErrors.HasActiveAssignments(assignments.Count));
            }

            EndAll(assignments, site, actor);
            site.Deactivate();
        }

        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);

        return Result.Success(SiteResponse.From(site));
    }

    private void EndAll(List<EmployeeSite> assignments, Site site, string actor)
    {
        var now = DateTimeOffset.UtcNow;
        var today = WorkCalendar.Today(now);
        foreach (var assignment in assignments)
        {
            // Through the entity's own rule: ends today at the latest, never before the start.
            assignment.Close(today);
            db.AddEmployeeAction(assignment.EmployeeId, EmployeeAuditActions.SiteAssignmentEnded, actor, now, site.Name);
        }
    }
}
