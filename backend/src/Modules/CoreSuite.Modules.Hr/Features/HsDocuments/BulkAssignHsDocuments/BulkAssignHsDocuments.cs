using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.HsDocuments.BulkAssignHsDocuments;

/// <summary>One or more H&amp;S documents for many employees.</summary>
/// <param name="EmployeeIds">1 to 500 distinct employees; duplicates are ignored.</param>
/// <param name="HsDocumentIds">1 to 20 distinct active H&amp;S documents; duplicates are ignored.</param>
/// <param name="ValidateOnly">When true, nothing is saved or queued and the answer says what would happen.</param>
public sealed record BulkAssignHsDocumentsRequest(
    Guid[]? EmployeeIds, Guid[]? HsDocumentIds, [property: JsonRequired] bool ValidateOnly);

public sealed class BulkAssignHsDocumentsValidator : AbstractValidator<BulkAssignHsDocumentsRequest>
{
    public BulkAssignHsDocumentsValidator()
    {
        RuleFor(request => request.EmployeeIds).BulkPeople();
        RuleFor(request => request.HsDocumentIds).Custom((ids, context) =>
        {
            if (ids is not { Length: > 0 })
            {
                context.AddFailure("Select at least one document.");
            }
            else if (ids.Distinct().Count() > BulkLimits.MaxHsDocuments)
            {
                context.AddFailure($"Select at most {BulkLimits.MaxHsDocuments} documents at a time.");
            }
        });
    }
}

public sealed class BulkAssignHsDocumentsHandler(HrDbContext db, ICurrentUser currentUser)
{
    public static BulkOutcome Decide(BulkPersonFacts? person, int missingDocuments) => person switch
    {
        null => BulkOutcome.NotFound,
        _ when !HsAcknowledgement.IsEligible(person.Status) => BulkOutcome.NotEligible,
        _ => missingDocuments > 0 ? BulkOutcome.Done : BulkOutcome.AlreadyAssigned,
    };

    public async Task<Result<BulkResult>> HandleAsync(BulkAssignHsDocumentsRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();
        var ids = request.EmployeeIds!.Distinct().ToArray();
        var documentIds = request.HsDocumentIds!.Distinct().ToArray();
        // Documents first, then employees, as an assignment of one document and a publish.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var documents = request.ValidateOnly
            ? await db.HsDocuments.AsNoTracking().Where(document => documentIds.Contains(document.Id)).ToListAsync(ct)
            : await db.LockHsDocumentsByIdAsync(documentIds, ct);
        if (documents.Count < documentIds.Length)
        {
            return Result.Failure<BulkResult>(HsDocumentErrors.NotFound);
        }

        if (documents.Exists(document => !document.IsActive))
        {
            return Result.Failure<BulkResult>(HsDocument.Inactive);
        }

        // Only the people who were locked: somebody who came to a limited member's site since is unknown to this request.
        var usable = request.ValidateOnly ? ids : [.. (await db.LockEmployeesForUseAsync(ids, ct)).Select(employee => employee.Id)];
        var people = await db.ReadBulkPeopleAsync(usable, ct);
        var holders = await HoldersAsync(documents, documentIds, ids, ct);
        var result = BulkPeople.Answer(
            ids, people, (person, id) => Decide(person, documents.Count(document => !holders.Contains((document.Id, id)))), 0);
        var done = result.DoneIds();
        if (request.ValidateOnly)
        {
            var waiting = await db.EmailOutbox.AsNoTracking().CountAsync(
                job => job.Kind == EmailOutboxKind.HsLink && job.Status == EmailOutboxStatus.Pending && done.Contains(job.EmployeeId!.Value), ct);
            return Result.Success(result with { EmailCount = done.Length - waiting });
        }

        int queued;
        try
        {
            queued = await AssignAsync(documents, holders, done, actor, ct);
        }
        catch (PostgresException exception) when (HsAcknowledgementConfiguration.IsDuplicateRow(exception))
        {
            return Result.Failure<BulkResult>(HsDocumentErrors.AssignmentConflict);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(result with { EmailCount = queued });
    }

    /// <summary>Who already holds the current version of which chosen document.</summary>
    private async Task<HashSet<(Guid DocumentId, Guid EmployeeId)>> HoldersAsync(
        List<HsDocument> documents, Guid[] documentIds, Guid[] ids, CancellationToken ct)
    {
        var current = documents.ToDictionary(document => document.Id, document => document.CurrentVersion);
        var rows = await db.HsAcknowledgements.AsNoTracking()
            .Where(row => documentIds.Contains(row.HsDocumentId) && ids.Contains(row.EmployeeId))
            .Select(row => new { row.HsDocumentId, row.EmployeeId, row.DocumentVersion })
            .ToListAsync(ct);
        return [.. rows.Where(row => row.DocumentVersion == current[row.HsDocumentId]).Select(row => (row.HsDocumentId, row.EmployeeId))];
    }

    // All rows of all documents first, then one queueing, so a person gets one email and the queue lock is taken last.
    private async Task<int> AssignAsync(
        List<HsDocument> documents, HashSet<(Guid DocumentId, Guid EmployeeId)> holders, Guid[] done, string actor, CancellationToken ct)
    {
        var clock = new AuditClock(DateTimeOffset.UtcNow);
        foreach (var document in documents)
        {
            var targets = done.Where(id => !holders.Contains((document.Id, id))).ToList();
            if (targets.Count > 0)
            {
                await db.WriteCurrentVersionRowsAsync(document, targets, actor, clock.Next(), ct);
            }
        }

        return (await db.QueueHsLinksAsync(done, clock.Next(), ct)).Count;
    }
}
