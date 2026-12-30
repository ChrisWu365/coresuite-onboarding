using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.BulkEmailHsLinks;

/// <summary>An email with a new H&amp;S link for many employees.</summary>
/// <param name="EmployeeIds">1 to 500 distinct employees; duplicates are ignored.</param>
/// <param name="ValidateOnly">When true, nothing is queued and the answer says what would happen.</param>
public sealed record BulkEmailHsLinksRequest(Guid[]? EmployeeIds, [property: JsonRequired] bool ValidateOnly);

public sealed class BulkEmailHsLinksValidator : AbstractValidator<BulkEmailHsLinksRequest>
{
    public BulkEmailHsLinksValidator() => RuleFor(request => request.EmployeeIds).BulkPeople();
}

public sealed class BulkEmailHsLinksHandler(HrDbContext db, ICurrentUser currentUser)
{
    public static BulkOutcome Decide(BulkPersonFacts? person, bool emailWaiting, bool linkRecent) => person switch
    {
        null => BulkOutcome.NotFound,
        _ when !HsAcknowledgement.IsEligible(person.Status) => BulkOutcome.NotEligible,
        _ when emailWaiting => BulkOutcome.EmailWaiting,
        _ => linkRecent ? BulkOutcome.LinkRecent : BulkOutcome.Done,
    };

    public async Task<Result<BulkResult>> HandleAsync(BulkEmailHsLinksRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        var ids = request.EmployeeIds!.Distinct().ToArray();
        var now = DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Only the people who were locked: somebody who came to a limited member's site since is unknown to this request.
        var usable = ids;
        if (!request.ValidateOnly)
        {
            usable = [.. (await db.LockEmployeesForUseAsync(ids, ct)).Select(employee => employee.Id)];
            await db.LockHsLinkQueueAsync(ct);
        }

        var people = await db.ReadBulkPeopleAsync(usable, ct);
        var facts = await ReadFactsAsync(ids, now - HsLinkEmails.QuietPeriod, ct);
        var result = BulkPeople.Answer(
            ids, people, (person, id) => Decide(person, facts.GetValueOrDefault(id)?.EmailWaiting == true, facts.GetValueOrDefault(id)?.LinkRecent == true), 0);
        var done = result.DoneIds();
        if (request.ValidateOnly)
        {
            return Result.Success(result with { EmailCount = done.Length });
        }

        var queued = await db.QueueHsLinksAsync(done, now, ct);
        await db.InsertAuditLogsAsync(
            [.. queued.Select(job => new AuditLog(
                AuditLog.EmployeeEntity, job.EmployeeId, EmployeeAuditActions.HsLinkEmailQueued, null, null, job.Id.ToString(), actor, now))],
            ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);

        // Only people whose job was really inserted are done.
        var inserted = queued.Select(job => job.EmployeeId).ToHashSet();
        List<BulkPerson> answered =
        [
            .. result.People.Select(person => person.Outcome == BulkOutcome.Done && !inserted.Contains(person.EmployeeId)
                ? person with { Outcome = BulkOutcome.EmailWaiting }
                : person),
        ];
        return Result.Success(new BulkResult(inserted.Count, inserted.Count, answered));
    }

    // Both facts in one statement: the sender does not take the queue lock, so between two statements it could commit a sent
    // email and its link, and the person would count as neither waiting nor recent.
    private async Task<Dictionary<Guid, LinkFacts>> ReadFactsAsync(Guid[] ids, DateTimeOffset since, CancellationToken ct) =>
        await db.Database.SqlQuery<LinkFacts>($"""
            SELECT e.id AS "Id",
                EXISTS (SELECT 1 FROM hr.email_outbox AS o WHERE o.tenant_id = {db.RequiredTenantId()} AND o.employee_id = e.id
                    AND o.kind = 'HsLink' AND o.status = 'Pending') AS "EmailWaiting",
                EXISTS (SELECT 1 FROM hr.hs_links AS l WHERE l.tenant_id = {db.RequiredTenantId()} AND l.employee_id = e.id
                    AND l.created_at > {since}) AS "LinkRecent"
            FROM hr.employees AS e WHERE e.tenant_id = {db.RequiredTenantId()} AND e.id = ANY({ids})
            """).ToDictionaryAsync(row => row.Id, ct);

    private sealed record LinkFacts(Guid Id, bool EmailWaiting, bool LinkRecent);
}
